import { formatDateTime, formatDuration } from '../../shared/components/format';

export function SlaBadge({ ticket }) {
  const remaining = new Date(ticket.slaDeadlineUtc).getTime() - Date.now();
  let text = remaining >= 0 ? `${formatDuration(remaining)} left` : `${formatDuration(remaining)} late`;
  if (ticket.slaState === 'Completed') text = ticket.isOverdue ? 'Missed' : 'Met';

  const tone = ticket.slaState === 'Completed' && ticket.isOverdue ? 'Overdue' : ticket.slaState;
  return (
    <span className={`sla sla-${tone}`} title={`Due ${formatDateTime(ticket.slaDeadlineUtc)}`}>
      {text}
    </span>
  );
}
