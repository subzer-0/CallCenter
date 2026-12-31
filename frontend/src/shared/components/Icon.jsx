const paths = {
  headset: 'M4 14v-2a8 8 0 0 1 16 0v2M4 14h3v5H5a1 1 0 0 1-1-1zM20 14h-3v5h2a1 1 0 0 0 1-1zM18 19c0 1.5-2 2-4 2',
  tickets: 'M4 6h16v4a2 2 0 0 0 0 4v4H4v-4a2 2 0 0 0 0-4zM14 6v2M14 11v2M14 16v2',
  plus: 'M12 5v14M5 12h14',
  inbox: 'M4 13l3-8h10l3 8v6H4zM4 13h5l1 2h4l1-2h5',
  clock: 'M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM12 8v4l3 2',
  log: 'M6 4h12v16H6zM9 9h6M9 12.5h6M9 16h3',
  filter: 'M4 7h16M7 12h10M10 17h4',
  signOut: 'M10 5H5v14h5M15 8l4 4-4 4M19 12H10',
};

/** Decorative only: always put text, visible or visually hidden, beside it. */
export function Icon({ name }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true">
      <path d={paths[name]} />
    </svg>
  );
}
