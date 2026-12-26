import { Link, useSearchParams } from 'react-router';
import { useQuery } from '../../shared/api/useQuery';
import { Field } from '../../shared/components/Field';
import { formatDateTime, humanize, toOptions } from '../../shared/components/format';
import { Pagination } from '../../shared/components/Pagination';
import { Empty, ErrorState, Loading } from '../../shared/components/States';
import { auditActions, searchAudit } from './api';

export function AuditPage() {
  const [params, setParams] = useSearchParams();
  const action = params.get('action') ?? '';
  const page = Math.max(1, Math.floor(Number(params.get('page'))) || 1);
  const audit = useQuery(`audit:${action}:${page}`, (signal) => searchAudit({ action, page }, signal));

  return (
    <>
      <header className="page-header">
        <h1>Audit log</h1>
      </header>
      <div className="filters">
        <Field
          label="Action"
          value={action}
          onChange={(value) => setParams(value ? { action: value } : {})}
          options={toOptions(auditActions, 'All')}
        />
      </div>
      {audit.isLoading && <Loading label="Loading audit log" />}
      {audit.error && <ErrorState message={audit.error} onRetry={audit.reload} />}
      {audit.data?.items.length === 0 && <Empty title="No entries match" />}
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
                    <strong>{humanize(entry.action)}</strong>
                  </td>
                  <td data-label="Change">
                    {entry.oldValue ?? 'None'} → {entry.newValue ?? 'None'}
                  </td>
                  <td data-label="By">
                    {entry.performedByName ?? 'System'}
                    {entry.performedByName && <span className="muted"> ({entry.performedByRole})</span>}
                  </td>
                  <td data-label="Time">{formatDateTime(entry.timestampUtc)}</td>
                  <td data-label="Record">
                    {entry.entityType === 'Ticket' ? (
                      <Link to={`/tickets/${entry.entityId}`}>Open ticket</Link>
                    ) : (
                      entry.entityType
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <Pagination
            {...audit.data}
            onChange={(next) => setParams({ ...(action && { action }), page: String(next) })}
          />
        </>
      )}
    </>
  );
}
