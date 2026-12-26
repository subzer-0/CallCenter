import { useId } from 'react';

/** One labelled input, select or textarea, with its error linked for screen readers. */
export function Field({ label, error, hint, type = 'text', options, onChange, ...rest }) {
  const id = useId();
  const message = error ?? hint;
  const shared = {
    ...rest,
    id,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': message ? `${id}-message` : undefined,
    onChange: (event) => onChange(event.target.value),
  };

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {options ? (
        <select {...shared}>
          {options.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label}
            </option>
          ))}
        </select>
      ) : type === 'textarea' ? (
        <textarea rows={5} {...shared} />
      ) : (
        <input type={type} {...shared} />
      )}
      {message && (
        <p id={`${id}-message`} className={error ? 'field-error' : 'field-hint'}>
          {message}
        </p>
      )}
    </div>
  );
}
