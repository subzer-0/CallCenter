const paths = {
  headset: 'M4 14v-2a8 8 0 0 1 16 0v2M4 14h3v5H5a1 1 0 0 1-1-1zM20 14h-3v5h2a1 1 0 0 0 1-1zM18 19c0 1.5-2 2-4 2',
  tickets: 'M4 6h16v4a2 2 0 0 0 0 4v4H4v-4a2 2 0 0 0 0-4zM14 6v2M14 11v2M14 16v2',
  plus: 'M12 5v14M5 12h14',
  inbox: 'M4 13l3-8h10l3 8v6H4zM4 13h5l1 2h4l1-2h5',
  clock: 'M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM12 8v4l3 2',
  log: 'M6 4h12v16H6zM9 9h6M9 12.5h6M9 16h3',
  filter: 'M4 7h16M7 12h10M10 17h4',
  team: 'M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7zM3 20v-1a6 6 0 0 1 12 0v1M15.5 4.3a3.5 3.5 0 0 1 0 6.4M17.5 14a6 6 0 0 1 3.5 5v1',
  alert: 'M12 4l9 16H3zM12 10v4M12 17v.01',
  activity: 'M3 12h4l3-7 4 14 3-7h4',
  back: 'M19 12H5M11 6l-6 6 6 6',
  arrow: 'M5 12h14M13 6l6 6-6 6',
  InboundCall: 'M6 4h3l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v3a2 2 0 0 1-2 2A14 14 0 0 1 4 6a2 2 0 0 1 2-2zM20 4l-5 5M15 5v4h4',
  OutboundCallback: 'M6 4h3l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v3a2 2 0 0 1-2 2A14 14 0 0 1 4 6a2 2 0 0 1 2-2zM15 9l5-5M16 4h4v4',
  Email: 'M4 6h16v12H4zM4 7l8 6 8-6',
  InternalNote: 'M5 4h14v11l-5 5H5zM19 15h-5v5M9 9h6M9 12.5h3',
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
