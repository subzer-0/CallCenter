import { useNavigate } from 'react-router';
import { Field } from '../../shared/components/Field';
import { toOptions } from '../../shared/components/format';
import { useForm } from '../../shared/components/useForm';
import { categories, createTicket, priorities } from './api';
import { validateNewTicket } from './validation';

export function NewTicketPage() {
  const navigate = useNavigate();
  const form = useForm({
    initial: {
      subject: '',
      description: '',
      customerPhone: '',
      customerReference: '',
      category: '',
      priority: 'Medium',
    },
    validate: validateNewTicket,
    submit: async (values) => {
      const ticket = await createTicket(values);
      await navigate(`/tickets/${ticket.id}`);
    },
  });

  return (
    <>
      <header className="page-header">
        <div>
          <h1>New ticket</h1>
          <p className="muted">Tell us what is wrong and how to reach you.</p>
        </div>
      </header>
      <form className="card stack narrow" onSubmit={form.handleSubmit} noValidate>
        {form.formError && (
          <p className="notice error" role="alert">
            {form.formError}
          </p>
        )}
        <Field label="Subject" {...form.field('subject')} />
        <Field label="Description" type="textarea" {...form.field('description')} />
        <div className="grid-2">
          <Field label="Category" options={toOptions(categories, 'Choose…')} {...form.field('category')} />
          <Field label="Priority" options={toOptions(priorities)} {...form.field('priority')} />
          <Field label="Phone number" type="tel" autoComplete="tel" {...form.field('customerPhone')} />
          <Field label="Your reference (optional)" {...form.field('customerReference')} />
        </div>
        <div>
          <button className="button" disabled={form.isSubmitting}>
            {form.isSubmitting ? 'Creating…' : 'Create ticket'}
          </button>
        </div>
      </form>
    </>
  );
}
