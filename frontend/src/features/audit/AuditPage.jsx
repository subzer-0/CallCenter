import { Link, useSearchParams } from 'react-router';
import { useQuery } from '../../shared/api/useQuery';
import { Field } from '../../shared/components/Field';
import { formatDateTime, humanize, toOptions } from '../../shared/components/format';
import { Person } from '../../shared/components/Avatar';
import { Icon } from '../../shared/components/Icon';
import { Pagination } from '../../shared/components/Pagination';
import { Empty, ErrorState, ListLoading } from '../../shared/components/States';
import { auditActions, searchAudit } from './api';

export function AuditPage() {
  const [params, setParams] = useSearchParams();
  const action = params.get('action') ?? '';
  const entityId = params.get('entityId') ?? '';
  const page = Math.max(1, Math.floor(Number(params.get('page'))) || 1);
  const audit = useQuery(`audit:${action}:${entityId}:${page}`, (signal) =>
    searchAudit({ action, entityId, page }, signal),
  );

  function update(name, value) {
    setParams((previous) => {
      const next = new URLSearchParams(previous);
      if (value) next.set(name, value);
      else next.delete(name);
      if (name !== 'page') next.delete('page');
      return next;
    });
  }

  return (
    <>
      <header className="page-header">
        <div>
          <h1>Audit log</h1>
          <p className="muted">Every change, who made it and when. Entries cannot be edited.</p>
        </div>
      </header>
      <div className="filters">
        <Field
          label="Action"
          value={action}
          onChange={(value) => update('action', value)}
          options={toOptions(auditActions, 'All')}
        />
        {entityId && (
          <>
            <span>
              Showing <Link to={`/tickets/${entityId}`}>one ticket</Link> only
            </span>
            <button type="button" className="button secondary" onClick={() => update('entityId', '')}>
              Show all tickets
            </button>
          </>
        )}
      </div>
      {audit.isLoading && <ListLoading label="Loading audit log" />}
      {audit.error && <ErrorState message={audit.error} onRetry={audit.reload} />}
      {audit.data?.items.length === 0 && <Empty title="No entries match" icon="log" />}
      {audit.data && audit.data.items.length > 0 && (
        <>
          <table className="table">
            <thead>
              <tr>
                <th>Action</th>
                <th>Change</th>
                <th>By</th>
                <th>Time</th>
                <th>Record</th>
              </tr>
            </thead>
            <tbody>
              {audit.data.items.map((entry) => (
                <tr key={entry.id}>
                  <td>
                    <strong className={`event event-${entry.action}`}>{humanize(entry.action)}</strong>
                  </td>
                  <td data-label="Change">
                    <span className="change">
                      {entry.oldValue && (
                        <>
                          <span className="old-value">{entry.oldValue}</span>
                          <Icon name="arrow" />
                          <span className="visually-hidden">changed to</span>
                        </>
                      )}
                      <span>{entry.newValue ?? 'None'}</span>
                    </span>
                  </td>
                  <td data-label="By">
                    <Person
                      name={entry.performedByName ?? 'System'}
                      detail={entry.performedByName && entry.performedByRole}
                    />
                  </td>
                  <td data-label="Time" className="nowrap">{formatDateTime(entry.timestampUtc)}</td>
                  <td data-label="Record" className="nowrap">
                    {entry.entityType === 'Ticket' ? (
                      <Link to={`/tickets/${entry.entityId}`}>Open ticket</Link>
                    ) : (
                      <Link to="/team">Open team</Link>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <Pagination {...audit.data} onChange={(next) => update('page', String(next))} />
        </>
      )}
    </>
  );
}
