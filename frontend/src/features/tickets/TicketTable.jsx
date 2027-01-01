import { Link } from 'react-router';
import { Person } from '../../shared/components/Avatar';
import { humanize } from '../../shared/components/format';
import { SlaBadge } from '../sla/SlaBadge';
import { PriorityTag } from './PriorityTag';

/** On small screens CSS turns each row into a card, using the data-label values, and the whole card opens the ticket. */
export function TicketTable({ tickets }) {
  return (
    <table className="table ticket-table">
      <thead>
        <tr>
          <th>Ticket</th>
          <th>Status</th>
          <th>Priority</th>
          <th>Customer</th>
          <th>Agent</th>
          <th>SLA</th>
        </tr>
      </thead>
      <tbody>
        {tickets.map((ticket) => (
          <tr key={ticket.id}>
            <td>
              <Link to={`/tickets/${ticket.id}`}>{ticket.subject}</Link>
              <div className="muted">
                {ticket.reference} · {humanize(ticket.category)}
              </div>
            </td>
            <td data-label="Status">
              <span className={`badge status-${ticket.status}`}>{humanize(ticket.status)}</span>
            </td>
            <td data-label="Priority">
              <PriorityTag priority={ticket.priority} />
            </td>
            <td data-label="Customer">{ticket.customerName}</td>
            <td data-label="Agent">
              {ticket.assignedAgentName ? (
                <Person name={ticket.assignedAgentName} />
              ) : (
                <span className="person muted">
                  <span className="avatar avatar-none" aria-hidden="true" />
                  Unassigned
                </span>
              )}
            </td>
            <td data-label="SLA">
              <SlaBadge ticket={ticket} />
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
