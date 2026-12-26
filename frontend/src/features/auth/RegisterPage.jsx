import { Link } from 'react-router';
import { Field } from '../../shared/components/Field';
import { useForm } from '../../shared/components/useForm';
import { register } from './api';
import { useAuth } from './AuthContext';
import { validateRegister } from './validation';

export function RegisterPage() {
  const { signIn } = useAuth();
  const form = useForm({
    initial: { fullName: '', username: '', email: '', password: '' },
    validate: validateRegister,
    submit: async (values) => signIn(await register(values)),
  });

  return (
    <main className="auth-page">
      <form className="card stack" onSubmit={form.handleSubmit} noValidate>
        <h1>Create a customer account</h1>
        {form.formError && (
          <p className="notice error" role="alert">
            {form.formError}
          </p>
        )}
        <Field label="Full name" autoComplete="name" {...form.field('fullName')} />
        <Field label="Username" autoComplete="username" {...form.field('username')} />
        <Field label="Email" type="email" autoComplete="email" {...form.field('email')} />
        <Field
          label="Password"
          type="password"
          autoComplete="new-password"
          hint="At least 8 characters, with a letter and a number."
          {...form.field('password')}
        />
        <button className="button" disabled={form.isSubmitting}>
          {form.isSubmitting ? 'Creating account…' : 'Create account'}
        </button>
        <p>
          Already registered? <Link to="/login">Sign in</Link>
        </p>
      </form>
    </main>
  );
}
