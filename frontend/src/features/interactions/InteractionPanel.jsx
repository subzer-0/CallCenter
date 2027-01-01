import { useQuery } from '../../shared/api/useQuery';
import { Field } from '../../shared/components/Field';
import { formatDateTime, humanize, toOptions } from '../../shared/components/format';
import { Icon } from '../../shared/components/Icon';
import { Empty, ErrorState, Loading } from '../../shared/components/States';
import { useForm } from '../../shared/components/useForm';
import { addInteraction, getInteractions, interactionTypes } from './api';

export function InteractionPanel({ ticketId, canAdd }) {
  const interactions = useQuery(`interactions:${ticketId}`, (signal) => getInteractions(ticketId, signal));
  return (
    <section className="card">
      <h2>Call log</h2>
      {canAdd && <InteractionForm ticketId={ticketId} onAdded={interactions.reload} />}
      {interactions.isLoading && <Loading label="Loading call log" />}
      {interactions.error && <ErrorState message={interactions.error} onRetry={interactions.reload} />}
      {interactions.data?.length === 0 && <Empty title="No calls or notes yet" icon="InboundCall" />}
      <ul className="notes">
        {interactions.data?.map((item) => (
          <li key={item.id}>
            <span className={`note-icon note-${item.type}`}>
              <Icon name={item.type} />
            </span>
            <div className="note-meta">
              <strong>{humanize(item.type)}</strong>
              <span className="muted">
                {item.agentName} · {formatDateTime(item.createdAtUtc)}
                {item.durationMinutes !== null && ` · ${item.durationMinutes} min`}
              </span>
            </div>
            <p className="prose">{item.notes}</p>
            {item.outcome && (
              <p className="note-outcome">
                <strong>Outcome:</strong> {item.outcome}
              </p>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}

function validate(values) {
  const errors = {};
  const minutes = values.durationMinutes.trim();
  if (!values.notes.trim() || values.notes.length > 4000) errors.notes = 'Write 1 to 4,000 characters.';
  if (minutes && (!/^\d+$/.test(minutes) || Number(minutes) > 1440))
    errors.durationMinutes = 'Enter whole minutes, from 0 to 1440.';
  if (values.outcome.length > 200) errors.outcome = 'Use 200 characters or fewer.';
  return errors;
}

function InteractionForm({ ticketId, onAdded }) {
  const form = useForm({
    initial: { type: 'InboundCall', notes: '', durationMinutes: '', outcome: '' },
    validate,
    submit: async (values) => {
      await addInteraction(ticketId, values);
      form.reset();
      onAdded();
    },
  });

  return (
    <form className="stack note-form" onSubmit={form.handleSubmit} noValidate>
      {form.formError && (
        <p className="notice error" role="alert">
          {form.formError}
        </p>
      )}
      <div className="grid-2">
        <Field label="Type" options={toOptions(interactionTypes)} {...form.field('type')} />
        {/* Not type="number": browsers report a mistyped number as empty, so it would be lost without an error. */}
        <Field label="Minutes (optional)" inputMode="numeric" {...form.field('durationMinutes')} />
      </div>
      <Field label="Notes" type="textarea" rows={3} {...form.field('notes')} />
      <Field label="Outcome (optional)" {...form.field('outcome')} />
      <div>
        <button className="button" disabled={form.isSubmitting}>
          {form.isSubmitting ? 'Adding…' : 'Add to log'}
        </button>
      </div>
    </form>
  );
}
