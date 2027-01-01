import { Link, useParams } from 'react-router';
import { useQuery } from '../../shared/api/useQuery';
import { Person } from '../../shared/components/Avatar';
import { formatDateTime, humanize } from '../../shared/components/format';
import { Icon } from '../../shared/components/Icon';
import { Empty, ErrorState, Loading } from '../../shared/components/States';
import { useUser } from '../auth/AuthContext';
import { InteractionPanel } from '../interactions/InteractionPanel';
import { SlaBadge } from '../sla/SlaBadge';
import { getHistory, getTicket } from './api';
import { PriorityTag } from './PriorityTag';
import { StatusTracker } from './StatusTracker';
import { TicketActions } from './TicketActions';

export function TicketDetailPage() {
  const { id = '' } = useParams();
  const user = useUser();
  const ticket = useQuery(`ticket:${id}`, (signal) => getTicket(id, signal));

  if (ticket.isLoading) return <Loading label="Loading ticket" />;
  if (!ticket.data) return <ErrorState message={ticket.error ?? 'Ticket not found.'} onRetry={ticket.reload} />;

  const data = ticket.data;
  const canAddNotes = (user.role === 'Admin' || data.assignedAgentId === user.id) && data.status !== 'Closed';

  const backToQueue = user.role === 'Agent' && !data.assignedAgentId;

  return (
    <>
      <Link className="back" to={backToQueue ? '/queue' : '/tickets'}>
        <Icon name="back" />
        {backToQueue ? 'Queue' : user.role === 'Admin' ? 'All tickets' : 'My tickets'}
      </Link>
      <header className="page-header">
        <div>
          <h1>{data.subject}</h1>
          <p className="muted">
            {data.reference} · Raised {formatDateTime(data.createdAtUtc)}
          </p>
        </div>
        <span className={`badge status-${data.status}`}>{humanize(data.status)}</span>
      </header>
      <StatusTracker status={data.status} />

      <div className="detail">
        <section className="card">
          <h2>Description</h2>
          <p className="prose">{data.description}</p>
        </section>

        {/* Before the call log, so that on a phone the actions are not below a long list of notes. */}
        <aside className="stack">
          {user.role !== 'Customer' && (
            <TicketActions ticket={data} onChanged={ticket.setData} onConflict={ticket.reload} />
          )}
          <Facts ticket={data} />
          <History ticket={data} />
          {user.role === 'Admin' && <Link to={`/audit?entityId=${data.id}`}>View audit log</Link>}
        </aside>

        {user.role !== 'Customer' && <InteractionPanel ticketId={data.id} canAdd={canAddNotes} />}
      </div>
    </>
  );
}

function Facts({ ticket }) {
  return (
    <section className="card">
      <h2>Details</h2>
      <dl className="facts">
        <dt>SLA</dt>
        <dd>
          <SlaBadge ticket={ticket} />
        </dd>
        <dt>Priority</dt>
        <dd>
          <PriorityTag priority={ticket.priority} />
        </dd>
        <dt>Category</dt>
        <dd>{humanize(ticket.category)}</dd>
        <dt>Agent</dt>
        <dd>{ticket.assignedAgentName ? <Person name={ticket.assignedAgentName} /> : 'Unassigned'}</dd>
        <dt>Customer</dt>
        <dd>
          <Person name={ticket.customerName} />
        </dd>
        <dt>Phone</dt>
        <dd>{ticket.customerPhone}</dd>
        <dt>Reference</dt>
        <dd>{ticket.customerReference ?? 'None'}</dd>
      </dl>
    </section>
  );
}

function History({ ticket }) {
  // updatedAtUtc is in the key, so the history reloads after every change.
  const history = useQuery(`history:${ticket.id}:${ticket.updatedAtUtc}`, (signal) => getHistory(ticket.id, signal));
  return (
    <section className="card">
      <h2>Status history</h2>
      {history.isLoading && <Loading />}
      {history.error && <ErrorState message={history.error} onRetry={history.reload} />}
      {history.data?.length === 0 && <Empty title="No changes yet" />}
      <ol className="timeline">
        {history.data?.map((item) => (
          <li key={`${item.changedAtUtc}-${item.status}`}>
            <strong>{humanize(item.status)}</strong>
            <span className="muted">{formatDateTime(item.changedAtUtc)}</span>
          </li>
        ))}
      </ol>
    </section>
  );
}
