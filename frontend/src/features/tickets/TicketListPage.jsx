import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { useQuery } from '../../shared/api/useQuery';
import { Field } from '../../shared/components/Field';
import { humanize, toOptions } from '../../shared/components/format';
import { Icon } from '../../shared/components/Icon';
import { Pagination } from '../../shared/components/Pagination';
import { Empty, ErrorState, ListLoading } from '../../shared/components/States';
import { useUser } from '../auth/AuthContext';
import { getAgents } from '../team/api';
import { categories, priorities, searchTickets, statuses } from './api';
import { TicketTable } from './TicketTable';

const filterNames = ['status', 'priority', 'category', 'sla', 'assignedAgentId'];

/** `fixed` holds filters the user cannot change, such as "unassigned" for the queue. */
export function TicketListPage({ title, subtitle, fixed = {} }) {
  const user = useUser();
  const [params, setParams] = useSearchParams();

  // Filters live in the URL, so refresh, back and shared links keep them.
  const chosen = Object.fromEntries(filterNames.map((name) => [name, params.get(name) ?? '']));
  const page = Math.max(1, Math.floor(Number(params.get('page'))) || 1);
  const filter = { ...chosen, ...fixed, page, pageSize: 10 };
  const tickets = useQuery(JSON.stringify(filter), (signal) => searchTickets(filter, signal));
  const hasFilters = filterNames.some((name) => chosen[name]);
  // Status has its own buttons, which are always in view, so the phone's filter button does not count it.
  const filterCount = filterNames.filter((name) => name !== 'status' && chosen[name]).length;
  // Finished tickets are never in the queue.
  const statusChoices = ['', ...(fixed.unassigned ? statuses.slice(0, 3) : statuses)];
  const [showFilters, setShowFilters] = useState(false);

  function update(name, value) {
    setParams((previous) => {
      const next = new URLSearchParams(previous);
      if (value) next.set(name, value);
      else next.delete(name);
      if (name !== 'page') next.delete('page');
      return next;
    });
  }

  const select = (name, label, values) => (
    <Field
      label={label}
      value={chosen[name] ?? ''}
      onChange={(value) => update(name, value)}
      options={toOptions(values, 'All')}
    />
  );

  return (
    <>
      <header className="page-header">
        <div>
          <h1>{title}</h1>
          <p className="muted">{subtitle}</p>
        </div>
        {user.role === 'Customer' && (
          <Link className="button" to="/tickets/new">
            <Icon name="plus" />
            New ticket
          </Link>
        )}
      </header>

      <div className="chips" role="group" aria-label="Status">
        {statusChoices.map((status) => (
          <button
            key={status}
            type="button"
            className="chip"
            aria-pressed={chosen.status === status}
            onClick={() => update('status', status)}
          >
            {status ? humanize(status) : 'All'}
          </button>
        ))}
      </div>

      {/* Shown on phones only, where the filters would push the tickets off the screen. */}
      <button
        type="button"
        className="button secondary filters-toggle"
        aria-expanded={showFilters}
        aria-controls="ticket-filters"
        onClick={() => setShowFilters(!showFilters)}
      >
        <Icon name="filter" />
        {showFilters ? 'Hide filters' : 'Filters'}
        {filterCount > 0 && ` (${filterCount} on)`}
      </button>
      <div id="ticket-filters" className={showFilters ? 'filters' : 'filters collapsed'}>
        {select('priority', 'Priority', priorities)}
        {select('category', 'Category', categories)}
        {user.role !== 'Customer' && select('sla', 'SLA', ['Approaching', 'Overdue'])}
        {user.role === 'Admin' && (
          <AgentFilter value={chosen.assignedAgentId ?? ''} onChange={(value) => update('assignedAgentId', value)} />
        )}
        {hasFilters && (
          <button type="button" className="button secondary" onClick={() => setParams({})}>
            Clear filters
          </button>
        )}
      </div>

      {tickets.isLoading && <ListLoading label="Loading tickets" />}
      {tickets.error && <ErrorState message={tickets.error} onRetry={tickets.reload} />}
      {tickets.data && tickets.data.items.length === 0 && (
        <Empty title="No tickets here">
          {page > 1 ? (
            <button type="button" className="button secondary" onClick={() => update('page', '')}>
              Back to first page
            </button>
          ) : hasFilters ? (
            <button type="button" className="button secondary" onClick={() => setParams({})}>
              Clear filters to see more
            </button>
          ) : (
            'New tickets will show up in this list.'
          )}
        </Empty>
      )}
      {tickets.data && tickets.data.items.length > 0 && (
        <>
          <TicketTable tickets={tickets.data.items} />
          <Pagination {...tickets.data} onChange={(next) => update('page', String(next))} />
        </>
      )}
    </>
  );
}

function AgentFilter({ value, onChange }) {
  const agents = useQuery('agents', getAgents);
  const options = (agents.data ?? []).map((agent) => ({ value: agent.id, label: agent.isActive ? agent.fullName : `${agent.fullName} (deactivated)` }));
  return (
    <Field
      label="Agent"
      value={value}
      onChange={onChange}
      error={agents.error && 'Agents could not be loaded.'}
      options={[{ value: '', label: 'All' }, ...options]}
    />
  );
}
