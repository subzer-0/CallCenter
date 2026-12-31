import { priorities } from './api';

/** Signal bars show the level at a glance, and the word keeps it readable without colour. */
export function PriorityTag({ priority }) {
  const level = priorities.indexOf(priority);
  return (
    <span className={`priority priority-${priority}`}>
      <span className="bars" aria-hidden="true">
        {priorities.map((name, index) => (
          <i key={name} className={index <= level ? 'on' : undefined} />
        ))}
      </span>
      {priority}
    </span>
  );
}
