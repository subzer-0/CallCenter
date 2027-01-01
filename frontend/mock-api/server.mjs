// Development only. A stand-in for the C# API for frontend work without SQL Server.
// Data lives in memory and resets on restart. Do not deploy this.
import { randomUUID } from 'node:crypto';
import { createServer } from 'node:http';

const port = 5080;
const password = 'Mock-Only-123';
const minute = 60_000;
const targets = { Critical: 60, High: 240, Medium: 1440, Low: 4320 }; // minutes
const priorities = ['Low', 'Medium', 'High', 'Critical'];
const transitions = {
  Open: ['InProgress'],
  InProgress: ['Escalated', 'Resolved'],
  Escalated: ['InProgress', 'Resolved'],
  Resolved: ['Closed'],
  Closed: [],
};
const ago = (minutes) => new Date(Date.now() - minutes * minute).toISOString();
const now = () => ago(0);

const user = (username, fullName, role) => ({
  id: randomUUID(), username, fullName, role, password,
});
const users = [
  user('admin', 'Amina Admin', 'Admin'),
  user('agent1', 'Alex Agent', 'Agent'),
  user('agent2', 'Bea Agent', 'Agent'),
  user('customer1', 'Chris Customer', 'Customer'),
  user('customer2', 'Dana Customer', 'Customer'),
];
const [, agent1, agent2, customer1, customer2] = users;
const sessions = new Map();
const tickets = [];
const interactions = [];
const audit = [];

class Problem extends Error {
  constructor(status, detail, errors) {
    super(detail);
    Object.assign(this, { status, errors });
  }
}

function record(ticket, action, oldValue, newValue, actor, at = now()) {
  audit.push({
    id: audit.length + 1, entityType: 'Ticket', entityId: ticket.id, action, oldValue, newValue,
    performedByRole: actor?.role ?? 'System', performedByName: actor?.fullName ?? null, timestampUtc: at,
  });
}

function addTicket(customer, subject, category, priority, minutesOld = 0, status = 'Open', agent = null) {
  const at = ago(minutesOld);
  const ticket = {
    id: randomUUID(), number: tickets.length + 1, subject, category, priority, status,
    description: `${subject}. Please help me with this as soon as you can.`,
    customerPhone: '+254 700 000 001', customerReference: null,
    customerId: customer.id, assignedAgentId: agent?.id ?? null, slaStart: at,
    isOverdue: false, createdAtUtc: at, updatedAtUtc: at, resolvedAtUtc: null, closedAtUtc: null,
  };
  tickets.push(ticket);
  record(ticket, 'Created', null, 'Open', customer, at);
  if (agent) record(ticket, 'Assigned', null, agent.username, users[0], ago(minutesOld - 1));
  const path = { InProgress: ['InProgress'], Escalated: ['InProgress', 'Escalated'], Closed: ['InProgress', 'Resolved', 'Closed'] };
  let previous = 'Open';
  (path[status] ?? []).forEach((next, index) => {
    record(ticket, 'StatusChanged', previous, next, agent, ago(minutesOld - 5 * (index + 1)));
    previous = next;
  });
  if (status === 'Closed') {
    ticket.resolvedAtUtc = ago(minutesOld - 10);
    ticket.closedAtUtc = ago(minutesOld - 15);
  }
  return ticket;
}

addTicket(customer1, 'Invoice charged twice this month', 'Billing', 'High', 200);
addTicket(customer1, 'Internet drops every hour', 'Technical', 'Critical', 20, 'InProgress', agent1);
addTicket(customer2, 'Router failed after update', 'Technical', 'High', 400, 'Escalated', agent1);
addTicket(customer2, 'Question about upgrade options', 'GeneralInquiry', 'Medium', 90, 'InProgress', agent2);
addTicket(customer1, 'Stop sending paper bills', 'Billing', 'Low', 2000, 'Closed', agent2);
for (let i = 1; i <= 9; i++) addTicket(i % 2 ? customer1 : customer2, `General question ${i}`, 'GeneralInquiry', 'Low', i * 30);

const isActive = (ticket) => !['Resolved', 'Closed'].includes(ticket.status);
const deadline = (ticket) => new Date(ticket.slaStart).getTime() + targets[ticket.priority] * minute;

function checkSla() {
  for (const ticket of tickets) {
    if (isActive(ticket) && !ticket.isOverdue && deadline(ticket) <= Date.now()) {
      ticket.isOverdue = true;
      record(ticket, 'SlaBreached', 'IsOverdue: false', 'IsOverdue: true', null);
    }
  }
}

function slaState(ticket) {
  if (!isActive(ticket)) return 'Completed';
  const remaining = deadline(ticket) - Date.now();
  if (ticket.isOverdue || remaining <= 0) return 'Overdue';
  return remaining <= (targets[ticket.priority] * minute) / 4 ? 'Approaching' : 'OnTrack';
}

function presentAgent(agent) {
  const held = tickets.filter((t) => t.assignedAgentId === agent.id && isActive(t));
  const count = (state) => held.filter((t) => slaState(t) === state).length;
  return {
    id: agent.id, fullName: agent.fullName, username: agent.username, isActive: !agent.deactivated,
    activeTickets: held.length, overdue: count('Overdue'), approaching: count('Approaching'),
  };
}

function recordAgent(agent, action, oldValue, newValue, actor) {
  record(agent, action, oldValue, newValue, actor);
  audit[audit.length - 1].entityType = 'User';
}

const nameOf = (id) => users.find((u) => u.id === id)?.fullName ?? null;

function present(ticket, viewer) {
  const { slaStart, number, ...rest } = ticket;
  return {
    ...rest,
    reference: `TKT-${String(number).padStart(5, '0')}`,
    customerName: nameOf(ticket.customerId),
    assignedAgentName: nameOf(ticket.assignedAgentId),
    slaState: slaState(ticket),
    slaDeadlineUtc: new Date(deadline(ticket)).toISOString(),
    allowedStatuses: viewer.role === 'Agent' && ticket.assignedAgentId === viewer.id ? transitions[ticket.status] : [],
  };
}

const canSee = (ticket, viewer) =>
  viewer.role === 'Admin' ||
  (viewer.role === 'Customer' && ticket.customerId === viewer.id) ||
  (viewer.role === 'Agent' && (!ticket.assignedAgentId || ticket.assignedAgentId === viewer.id));

function paged(items, query) {
  const page = Number(query.get('page') ?? 1);
  const pageSize = Number(query.get('pageSize') ?? 10);
  return { items: items.slice((page - 1) * pageSize, page * pageSize), page, pageSize, totalCount: items.length };
}

function need(viewer, ...roles) {
  if (!roles.includes(viewer.role)) throw new Problem(403, 'You do not have access to this.');
}

function newSession(account) {
  const accessToken = randomUUID();
  sessions.set(accessToken, account);
  const { password: _hidden, ...safe } = account;
  return { accessToken, expiresAtUtc: ago(-60), user: safe };
}

function handle(method, path, query, body, token) {
  const route = `${method} ${path}`;
  if (route === 'POST /auth/login') {
    const name = String(body.username ?? '').toLowerCase();
    const account = users.find((u) => u.username === name && u.password === body.password);
    if (!account || account.deactivated) throw new Problem(401, 'The username or password is wrong.');
    return [200, newSession(account)];
  }
  if (route === 'POST /auth/register') {
    const username = String(body.username).toLowerCase();
    if (users.some((u) => u.username === username)) throw new Problem(409, 'That user name is already registered.');
    const account = { ...user(username, body.fullName, 'Customer'), password: body.password };
    users.push(account);
    return [201, newSession(account)];
  }

  const viewer = sessions.get(token);
  if (!viewer || viewer.deactivated) throw new Problem(401, 'Sign in to continue.');
  checkSla();

  if (route === 'GET /agents') {
    need(viewer, 'Admin');
    return [200, users.filter((u) => u.role === 'Agent').map(presentAgent)];
  }
  if (route === 'POST /agents') {
    need(viewer, 'Admin');
    const username = String(body.username).toLowerCase();
    if (users.some((u) => u.username === username)) throw new Problem(409, 'That username is already taken.');
    const agent = { ...user(username, body.fullName, 'Agent'), password: body.password };
    users.push(agent);
    recordAgent(agent, 'AgentCreated', null, agent.username, viewer);
    return [201, presentAgent(agent)];
  }
  const change = route.match(/^POST \/agents\/([^/]+)\/(deactivate|reactivate)$/);
  if (change) {
    need(viewer, 'Admin');
    const agent = users.find((u) => u.id === change[1] && u.role === 'Agent');
    if (!agent) throw new Problem(404, 'Agent was not found.');
    const leaving = change[2] === 'deactivate';
    if (leaving === Boolean(agent.deactivated)) throw new Problem(409, 'The agent is already in that state.');
    agent.deactivated = leaving;
    const [before, after] = leaving ? ['active', 'deactivated'] : ['deactivated', 'active'];
    recordAgent(agent, leaving ? 'AgentDeactivated' : 'AgentReactivated', `${agent.username}: ${before}`, `${agent.username}: ${after}`, viewer);
    for (const held of leaving ? tickets.filter((t) => t.assignedAgentId === agent.id && isActive(t)) : []) {
      held.assignedAgentId = null;
      held.updatedAtUtc = now();
      record(held, 'Unassigned', agent.username, null, viewer);
    }
    return [200, presentAgent(agent)];
  }
  if (route === 'GET /audit-logs') {
    need(viewer, 'Admin');
    const action = query.get('action');
    const entityId = query.get('entityId');
    return [200, paged(audit
      .filter((a) => (!action || a.action === action) && (!entityId || a.entityId === entityId))
      .sort((a, b) => b.timestampUtc.localeCompare(a.timestampUtc)), query)];
  }
  if (route === 'GET /sla/summary') {
    need(viewer, 'Admin');
    const count = (state) => tickets.filter((t) => slaState(t) === state).length;
    const active = tickets.filter(isActive);
    return [200, {
      active: active.length, approaching: count('Approaching'), overdue: count('Overdue'),
      unassigned: active.filter((t) => !t.assignedAgentId).length,
    }];
  }
  if (route === 'GET /tickets') {
    const same = (name, value) => !query.get(name) || query.get(name) === value;
    const found = tickets.filter((t) => canSee(t, viewer) && same('status', t.status) && same('priority', t.priority) &&
      same('category', t.category) && same('assignedAgentId', t.assignedAgentId) && same('sla', slaState(t)) &&
      (query.get('unassigned') !== 'true' || !t.assignedAgentId));
    found.sort((a, b) => b.createdAtUtc.localeCompare(a.createdAtUtc));
    return [200, paged(found.map((t) => present(t, viewer)), query)];
  }
  if (route === 'POST /tickets') {
    need(viewer, 'Customer');
    if (!String(body.subject ?? '').trim()) throw new Problem(400, 'Invalid', { Subject: ['Subject is required.'] });
    const ticket = addTicket(viewer, body.subject.trim(), body.category, body.priority);
    Object.assign(ticket, {
      description: body.description, customerPhone: body.customerPhone, customerReference: body.customerReference,
    });
    return [201, present(ticket, viewer)];
  }

  const [, collection, id, action] = path.split('/');
  const ticket = collection === 'tickets' && tickets.find((t) => t.id === id);
  const isClaim = method === 'POST' && action === 'claim' && viewer.role === 'Agent';
  if (!ticket || (!canSee(ticket, viewer) && !isClaim)) throw new Problem(404, 'Ticket not found.');
  const isMine = ticket.assignedAgentId === viewer.id;
  const done = () => {
    ticket.updatedAtUtc = now();
    return [200, present(ticket, viewer)];
  };

  switch (`${method} ${action ?? ''}`) {
    case 'GET ':
      return [200, present(ticket, viewer)];
    case 'GET history':
      return [200, audit
        .filter((a) => a.entityId === id && ['Created', 'StatusChanged', 'Reopened'].includes(a.action))
        .map((a) => ({ status: a.newValue, changedAtUtc: a.timestampUtc }))];
    case 'POST claim':
      need(viewer, 'Agent');
      if (!isActive(ticket)) throw new Problem(409, 'Finished tickets cannot be claimed.');
      if (ticket.assignedAgentId) throw new Problem(409, 'Another agent has already claimed this ticket.');
      ticket.assignedAgentId = viewer.id;
      record(ticket, 'Assigned', null, viewer.username, viewer);
      return done();
    case 'PUT assignee': {
      need(viewer, 'Admin');
      const agent = users.find((u) => u.id === body.agentId && u.role === 'Agent' && !u.deactivated);
      if (!agent) throw new Problem(400, 'Invalid', { AgentId: ['Choose an active agent.'] });
      if (!isActive(ticket)) throw new Problem(409, 'Finished tickets cannot be assigned.');
      if (ticket.assignedAgentId === agent.id) throw new Problem(409, 'This agent already has the ticket.');
      const previous = users.find((u) => u.id === ticket.assignedAgentId);
      ticket.assignedAgentId = agent.id;
      record(ticket, previous ? 'Reassigned' : 'Assigned', previous?.username ?? null, agent.username, viewer);
      return done();
    }
    case 'PUT status': {
      need(viewer, 'Agent');
      if (!isMine) throw new Problem(403, 'Only the assigned agent can change the status.');
      if (!transitions[ticket.status].includes(body.status))
        throw new Problem(409, `A ticket cannot move from ${ticket.status} to ${body.status}.`);
      record(ticket, 'StatusChanged', ticket.status, body.status, viewer);
      ticket.status = body.status;
      if (body.status === 'Resolved') ticket.resolvedAtUtc = now();
      if (body.status === 'Closed') ticket.closedAtUtc = now();
      return done();
    }
    case 'PUT priority': {
      need(viewer, 'Agent', 'Admin');
      if (viewer.role === 'Agent' && !isMine) throw new Problem(403, 'Only the assigned agent can change the priority.');
      if (!isActive(ticket)) throw new Problem(409, 'Finished tickets cannot change priority.');
      const raised = priorities.indexOf(body.priority) - priorities.indexOf(ticket.priority);
      if (raised === 0) throw new Problem(409, 'The ticket already has this priority.');
      if (raised < 0 && viewer.role === 'Agent') throw new Problem(403, 'Only an admin can lower the priority.');
      record(ticket, raised > 0 ? 'PriorityEscalated' : 'PriorityLowered', ticket.priority, body.priority, viewer);
      ticket.priority = body.priority;
      return done();
    }
    case 'POST reopen':
      need(viewer, 'Admin');
      if (ticket.status !== 'Closed') throw new Problem(409, 'Only closed tickets can be reopened.');
      record(ticket, 'Reopened', 'Closed', 'Open', viewer);
      Object.assign(ticket, { status: 'Open', slaStart: now(), isOverdue: false, resolvedAtUtc: null, closedAtUtc: null });
      return done();
    case 'GET interactions':
      need(viewer, 'Agent', 'Admin');
      return [200, interactions.filter((i) => i.ticketId === id).reverse()];
    case 'POST interactions': {
      need(viewer, 'Agent', 'Admin');
      if (viewer.role === 'Agent' && !isMine) throw new Problem(403, 'Only the assigned agent can add notes.');
      if (ticket.status === 'Closed') throw new Problem(409, 'Closed tickets cannot be changed.');
      const item = { id: randomUUID(), ticketId: id, ...body, agentName: viewer.fullName, createdAtUtc: now() };
      interactions.push(item);
      return [201, item];
    }
    default:
      throw new Problem(404, 'Not found.');
  }
}

createServer(async (request, response) => {
  const url = new URL(request.url, `http://localhost:${port}`);
  let status;
  let payload;
  try {
    let text = '';
    for await (const chunk of request) text += chunk;
    const token = request.headers.authorization?.replace('Bearer ', '');
    [status, payload] = handle(
      request.method, url.pathname.replace(/^\/api/, ''), url.searchParams, text ? JSON.parse(text) : {}, token);
  } catch (error) {
    if (!(error instanceof Problem)) console.error(error);
    status = error.status ?? 500;
    payload = { status, title: error.status ? error.message : 'Unexpected error', detail: error.message, errors: error.errors };
  }
  response.writeHead(status, { 'Content-Type': 'application/json' }).end(JSON.stringify(payload));
}).listen(port, '127.0.0.1', () => {
  console.log(`Mock API on http://localhost:${port}`);
  console.log(`Users: admin, agent1, agent2, customer1, customer2. Password for all: ${password}`);
});
