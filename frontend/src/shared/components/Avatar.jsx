/** Initials beside a name. Decorative: the name itself is always shown as text. */
export function Avatar({ name }) {
  const words = name.trim().split(/\s+/);
  const initials = words.length > 1 ? words[0][0] + words[words.length - 1][0] : name.slice(0, 2);
  // The same name always gets the same colour.
  const tone = [...name].reduce((sum, letter) => sum + letter.codePointAt(0), 0) % 5;
  return (
    <span className={`avatar avatar-${tone}`} aria-hidden="true">
      {initials.toUpperCase()}
    </span>
  );
}

export function Person({ name, detail }) {
  return (
    <span className="person">
      <Avatar name={name} />
      <span>
        {name}
        {detail && <small>{detail}</small>}
      </span>
    </span>
  );
}
