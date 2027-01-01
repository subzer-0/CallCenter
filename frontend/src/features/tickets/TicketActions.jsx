import { useState } from 'react';
import { ApiError, errorMessage } from '../../shared/api/client';
import { useQuery } from '../../shared/api/useQuery';
import { Field } from '../../shared/components/Field';
import { humanize, toOptions } from '../../shared/components/format';
import { useUser } from '../auth/AuthContext';
import { describeWorkload, getAgents } from '../team/api';
import { assignTicket, changePriority, changeStatus, claimTicket, priorities, reopenTicket } from './api';

/** Hides actions the user cannot take. The API checks every one of them again. */
export function TicketActions({ ticket, onChanged, onConflict }) {
  const user = useUser();
  const [isBusy, setIsBusy] = useState(false);
  const [error, setError] = useState();

  const isMine = ticket.assignedAgentId === user.id;
  const isActive = ticket.status !== 'Resolved' && ticket.status !== 'Closed';
  const canClaim = user.role === 'Agent' && !ticket.assignedAgentId && isActive;
  const canChangePriority = isActive && (user.role === 'Admin' || isMine);
  const canAssign = user.role === 'Admin' && isActive;
  const canReopen = user.role === 'Admin' && ticket.status === 'Closed';
  if (!canClaim && !canChangePriority && !canAssign && !canReopen && ticket.allowedStatuses.length === 0) return null;

  // Agents may only raise priority, so an SLA cannot be relaxed by the person it measures.
  const allowedPriorities = user.role === 'Admin' ? priorities : priorities.slice(priorities.indexOf(ticket.priority));

  async function run(action, reloadOnConflict = true) {
    setIsBusy(true);
    setError(undefined);
    try {
      onChanged(await action());
    } catch (caught) {
      setError(errorMessage(caught));
      // 409 means someone else changed the ticket first, so show its current state.
      if (reloadOnConflict && caught instanceof ApiError && caught.status === 409) onConflict();
    } finally {
      setIsBusy(false);
    }
  }

  return (
    <section className="card">
      <h2>Actions</h2>
      <fieldset className="stack" disabled={isBusy}>
        {error && (
          <p className="notice error" role="alert">
            {error}
          </p>
        )}
        {/* After a lost claim the ticket belongs to another agent, so reloading it would only give a 404. */}
        {canClaim && (
          <button type="button" className="button" onClick={() => run(() => claimTicket(ticket.id), false)}>
            Claim ticket
          </button>
        )}
        {/* The server sends allowedStatuses, so the workflow rules live in one place. */}
        {ticket.allowedStatuses.length > 0 && (
          <div className="row actions">
            {/* The last one is the step forward, so it gets the strong button. */}
            {ticket.allowedStatuses.map((status, index) => (
              <button
                key={status}
                type="button"
                className={index === ticket.allowedStatuses.length - 1 ? 'button' : 'button secondary'}
                onClick={() => run(() => changeStatus(ticket.id, status))}
              >
                Move to {humanize(status).toLowerCase()}
              </button>
            ))}
          </div>
        )}
        {canReopen && (
          <button type="button" className="button" onClick={() => run(() => reopenTicket(ticket.id))}>
            Reopen ticket
          </button>
        )}
        {canChangePriority && (
          <Field
            label="Priority"
            value={ticket.priority}
            onChange={(value) => run(() => changePriority(ticket.id, value))}
            options={toOptions(allowedPriorities)}
          />
        )}
        {canAssign && (
          <AssignField ticket={ticket} onAssign={(agentId) => run(() => assignTicket(ticket.id, agentId))} />
        )}
      </fieldset>
    </section>
  );
}

function AssignField({ ticket, onAssign }) {
  const agents = useQuery('agents', getAgents);
  const options = (agents.data ?? [])
    .filter((agent) => agent.isActive || agent.id === ticket.assignedAgentId)
    .map((agent) => ({ value: agent.id, label: `${agent.fullName} (${describeWorkload(agent)})` }));
  return (
    <Field
      label="Assigned agent"
      value={ticket.assignedAgentId ?? ''}
      onChange={async (agentId) => {
        if (!agentId) return;
        await onAssign(agentId);
        agents.reload(); // The counts beside the names have changed.
      }}
      error={agents.error && 'Agents could not be loaded.'}
      options={ticket.assignedAgentId ? options : [{ value: '', label: 'Choose an agent…' }, ...options]}
    />
  );
}
