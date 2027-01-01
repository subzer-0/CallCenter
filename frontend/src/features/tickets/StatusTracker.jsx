import { humanize } from '../../shared/components/format';

/** How far a ticket has come. Escalated is a detour from In progress, so the two share a step. */
export function StatusTracker({ status }) {
  const steps = ['Open', status === 'Escalated' ? 'Escalated' : 'InProgress', 'Resolved', 'Closed'];
  const current = steps.indexOf(status);
  return (
    <ol className="tracker" aria-label="Progress">
      {steps.map((step, index) => (
        <li
          key={step}
          className={index < current ? 'done' : index === current ? `current current-${step}` : undefined}
          aria-current={index === current ? 'step' : undefined}
        >
          {humanize(step)}
        </li>
      ))}
    </ol>
  );
}
