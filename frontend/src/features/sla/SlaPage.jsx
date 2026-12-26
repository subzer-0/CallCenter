import { useQuery } from '../../shared/api/useQuery';
import { Empty, ErrorState, Loading } from '../../shared/components/States';
import { searchTickets } from '../tickets/api';
import { TicketTable } from '../tickets/TicketTable';
import { Link } from 'react-router';
import { getSlaSummary } from './api';

export function SlaPage() {
  const summary = useQuery('sla-summary', getSlaSummary);
  return (
    <>
      <header className="page-header">
        <h1>SLA overview</h1>
      </header>
      {summary.isLoading && <Loading label="Loading summary" />}
      {summary.error && <ErrorState message={summary.error} onRetry={summary.reload} />}
      {summary.data && (
        <dl className="stats">
          <Stat label="Overdue" value={summary.data.overdue} tone="Overdue" />
          <Stat label="Approaching" value={summary.data.approaching} tone="Approaching" />
          <Stat label="Active" value={summary.data.active} />
          <Stat label="Unassigned" value={summary.data.unassigned} />
        </dl>
      )}
      <SlaTickets title="Overdue" sla="Overdue" />
      <SlaTickets title="Approaching deadline" sla="Approaching" />
    </>
  );
}

function Stat({ label, value, tone }) {
  return (
    <div className={`stat ${tone && value > 0 ? `stat-${tone}` : ''}`}>
      <dt>{label}</dt>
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
      {tickets.isLoading && <Loading />}
      {tickets.error && <ErrorState message={tickets.error} onRetry={tickets.reload} />}
      {tickets.data?.items.length === 0 && <Empty title="Nothing here right now" />}
      {tickets.data && tickets.data.items.length > 0 && <TicketTable tickets={tickets.data.items} />}
    </section>
  );
}
