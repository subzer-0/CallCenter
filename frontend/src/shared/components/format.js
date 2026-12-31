/** "InProgress" becomes "In progress", and "SlaBreached" becomes "SLA breached". */
export function humanize(value) {
  const words = value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
  return (words.charAt(0).toUpperCase() + words.slice(1)).replace(/^Sla\b/, 'SLA');
}

/** The API sends UTC. This shows it in the viewer's own time zone. */
export function formatDateTime(utc) {
  return new Date(utc).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

export function formatDuration(milliseconds) {
  const minutes = Math.max(1, Math.round(Math.abs(milliseconds) / 60_000));
  if (minutes < 60) return `${minutes}m`;
  const hours = Math.floor(minutes / 60);
  if (hours < 48) return minutes % 60 ? `${hours}h ${minutes % 60}m` : `${hours}h`;
  return `${Math.floor(hours / 24)}d`;
}

export function toOptions(values, emptyLabel) {
  const options = values.map((value) => ({ value, label: humanize(value) }));
  return emptyLabel ? [{ value: '', label: emptyLabel }, ...options] : options;
}
