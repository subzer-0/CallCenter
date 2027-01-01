import { useQuery } from '../../shared/api/useQuery';
import { Icon } from '../../shared/components/Icon';
import { Empty, ErrorState, ListLoading, Loading } from '../../shared/components/States';
import { searchTickets } from '../tickets/api';
import { TicketTable } from '../tickets/TicketTable';
import { Link } from 'react-router';
import { getSlaSummary } from './api';

export function SlaPage() {
  const summary = useQuery('sla-summary', getSlaSummary);
  return (
    <>
      <header className="page-header">
        <div>
          <h1>SLA overview</h1>
          <p className="muted">Which tickets are late, and which will be soon.</p>
        </div>
      </header>
      {summary.isLoading && <Loading label="Loading summary" />}
      {summary.error && <ErrorState message={summary.error} onRetry={summary.reload} />}
      {summary.data && (
        <dl className="stats">
          <Stat label="Overdue" value={summary.data.overdue} icon="alert" tone="Overdue" />
          <Stat label="Approaching" value={summary.data.approaching} icon="clock" tone="Approaching" />
          <Stat label="Active" value={summary.data.active} icon="activity" />
          <Stat label="Unassigned" value={summary.data.unassigned} icon="inbox" />
        </dl>
      )}
      <SlaTickets title="Overdue" sla="Overdue" />
      <SlaTickets title="Approaching deadline" sla="Approaching" />
    </>
  );
}

function Stat({ label, value, icon, tone }) {
  return (
    <div className={`stat ${tone && value > 0 ? `stat-${tone}` : ''}`}>
      <dt>
        <Icon name={icon} />
        {label}
      </dt>
      <dd>{value}</dd>
    </div>
  );
}

function SlaTickets({ title, sla }) {
  const tickets = useQuery(`sla-tickets:${sla}`, (signal) => searchTickets({ sla, pageSize: 10 }, signal));
  return (
    <section className="section">
      <div className="section-header">
        <h2>{title}</h2>
        <Link to={`/tickets?sla=${sla}`}>See all</Link>
      </div>
      {tickets.isLoading && <ListLoading rows={3} />}
      {tickets.error && <ErrorState message={tickets.error} onRetry={tickets.reload} />}
      {tickets.data?.items.length === 0 && <Empty title="Nothing here right now" icon="clock" />}
      {tickets.data && tickets.data.items.length > 0 && <TicketTable tickets={tickets.data.items} />}
    </section>
  );
}
