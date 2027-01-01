import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { errorMessage } from '../../shared/api/client';
import { useQuery } from '../../shared/api/useQuery';
import { Person } from '../../shared/components/Avatar';
import { Field } from '../../shared/components/Field';
import { Icon } from '../../shared/components/Icon';
import { Empty, ErrorState, ListLoading } from '../../shared/components/States';
import { useForm } from '../../shared/components/useForm';
import { validateRegister } from '../auth/validation';
import { createAgent, deactivateAgent, getAgents, reactivateAgent } from './api';

export function TeamPage() {
  const agents = useQuery('agents', getAgents);
  const [isAdding, setIsAdding] = useState(false);
  const [leaving, setLeaving] = useState(null);
  const [busyId, setBusyId] = useState(null);
  const [message, setMessage] = useState(null);

  async function run(agent, action, success) {
    setBusyId(agent.id);
    setMessage(null);
    try {
      await action(agent.id);
      setMessage({ text: success });
    } catch (error) {
      setMessage({ text: errorMessage(error), isError: true });
    } finally {
      setBusyId(null);
      agents.reload();
    }
  }

  const busiest = Math.max(1, ...(agents.data ?? []).map((agent) => agent.activeTickets));

  return (
    <>
      <header className="page-header">
        <div>
          <h1>Team</h1>
          <p className="muted">Who is working on what, and who can sign in.</p>
        </div>
        {!isAdding && (
          <button type="button" className="button" onClick={() => setIsAdding(true)}>
            <Icon name="plus" />
            Add agent
          </button>
        )}
      </header>

      {isAdding && (
        <AgentForm
          onCancel={() => setIsAdding(false)}
          onAdded={(agent) => {
            setIsAdding(false);
            setMessage({ text: `${agent.fullName} can now sign in as ${agent.username}.` });
            agents.reload();
          }}
        />
      )}
      {message && (
        <p className={`notice page-notice ${message.isError ? 'error' : 'success'}`} role={message.isError ? 'alert' : 'status'}>
          {message.text}
        </p>
      )}

      {agents.isLoading && <ListLoading label="Loading team" rows={3} />}
      {agents.error && <ErrorState message={agents.error} onRetry={agents.reload} />}
      {agents.data?.length === 0 && <Empty title="No agents yet" icon="team">Add one to start assigning tickets.</Empty>}
      {agents.data && agents.data.length > 0 && (
        <table className="table">
          <thead>
            <tr>
              <th>Agent</th>
              <th>Active tickets</th>
              <th>Overdue</th>
              <th>Due soon</th>
              <th>Account</th>
              <th>
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {agents.data.map((agent) => (
              <tr key={agent.id}>
                <td>
                  <Person name={agent.fullName} detail={agent.username} />
                </td>
                <td data-label="Active">
                  <span className="workload">
                    <span className="workload-bar" aria-hidden="true">
                      <i style={{ width: `${(agent.activeTickets / busiest) * 100}%` }} />
                    </span>
                    {agent.activeTickets}
                  </span>
                </td>
                <td data-label="Overdue">
                  {agent.overdue > 0 ? (
                    <Link className="sla sla-Overdue" to={`/tickets?assignedAgentId=${agent.id}&sla=Overdue`}>
                      {agent.overdue} overdue
                    </Link>
                  ) : (
                    <span className="muted">None</span>
                  )}
                </td>
                <td data-label="Due soon">
                  {agent.approaching > 0 ? (
                    <Link className="sla sla-Approaching" to={`/tickets?assignedAgentId=${agent.id}&sla=Approaching`}>
                      {agent.approaching} due soon
                    </Link>
                  ) : (
                    <span className="muted">None</span>
                  )}
                </td>
                <td data-label="Account">
                  <span className={`badge ${agent.isActive ? 'status-Resolved' : ''}`}>
                    {agent.isActive ? 'Active' : 'Deactivated'}
                  </span>
                </td>
                <td>
                  <div className="row row-actions">
                    <Link className="button secondary" to={`/tickets?assignedAgentId=${agent.id}`}>
                      Tickets<span className="visually-hidden"> of {agent.fullName}</span>
                    </Link>
                    <button
                      type="button"
                      className={agent.isActive ? 'button secondary danger' : 'button secondary'}
                      disabled={busyId === agent.id}
                      onClick={() =>
                        agent.isActive
                          ? setLeaving(agent)
                          : run(agent, reactivateAgent, `${agent.fullName} can sign in again.`)
                      }
                    >
                      {agent.isActive ? 'Deactivate' : 'Reactivate'}
                      <span className="visually-hidden"> {agent.fullName}</span>
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {leaving && (
        <DeactivateDialog
          agent={leaving}
          onClose={() => setLeaving(null)}
          onConfirm={() => {
            setLeaving(null);
            run(leaving, deactivateAgent, `${leaving.fullName} has been deactivated.`);
          }}
        />
      )}
    </>
  );
}

function AgentForm({ onAdded, onCancel }) {
  const form = useForm({
    initial: { fullName: '', username: '', password: '' },
    validate: validateRegister,
    submit: async (values) => onAdded(await createAgent(values)),
  });

  return (
    <form className="card stack narrow agent-form" onSubmit={form.handleSubmit} noValidate>
      <h2>Add an agent</h2>
      {form.formError && (
        <p className="notice error" role="alert">
          {form.formError}
        </p>
      )}
      <div className="grid-2">
        <Field label="Full name" autoComplete="off" {...form.field('fullName')} />
        <Field label="Username" autoComplete="off" autoCapitalize="none" spellCheck={false} {...form.field('username')} />
      </div>
      <Field
        label="First password"
        type="password"
        autoComplete="new-password"
        hint="At least 12 characters. Give it to the agent privately."
        {...form.field('password')}
      />
      <div className="row">
        <button className="button" disabled={form.isSubmitting}>
          {form.isSubmitting ? 'Adding…' : 'Add agent'}
        </button>
        <button type="button" className="button secondary" onClick={onCancel}>
          Cancel
        </button>
      </div>
    </form>
  );
}

/** The browser's own dialog keeps the focus inside it and closes on Escape. */
function DeactivateDialog({ agent, onClose, onConfirm }) {
  const dialog = useRef(null);
  useEffect(() => {
    if (!dialog.current.open) dialog.current.showModal();
  }, []);

  const count = agent.activeTickets;
  return (
    <dialog ref={dialog} className="dialog" aria-labelledby="deactivate-title" onClose={onClose}>
      <h2 id="deactivate-title">Deactivate {agent.fullName}?</h2>
      <p>They will be signed out now and cannot sign in again until you reactivate them.</p>
      {count > 0 && (
        <p>
          {count === 1 ? 'Their active ticket goes' : `Their ${count} active tickets go`} back to the unassigned queue.
        </p>
      )}
      <div className="row">
        <button type="button" className="button secondary" onClick={onClose}>
          Cancel
        </button>
        <button type="button" className="button danger" onClick={onConfirm}>
          Deactivate
        </button>
      </div>
    </dialog>
  );
}
