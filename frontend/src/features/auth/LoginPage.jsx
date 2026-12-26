import { Link } from 'react-router';
import { Field } from '../../shared/components/Field';
import { useForm } from '../../shared/components/useForm';
import { login } from './api';
import { useAuth } from './AuthContext';
import { validateLogin } from './validation';

export function LoginPage() {
  const { signIn } = useAuth();
  const form = useForm({
    initial: { usernameOrEmail: '', password: '' },
    validate: validateLogin,
    submit: async (values) => signIn(await login(values)),
  });

  return (
    <main className="auth-page">
      <form className="card stack" onSubmit={form.handleSubmit} noValidate>
        <h1>Sign in</h1>
        {form.formError && (
          <p className="notice error" role="alert">
            {form.formError}
          </p>
        )}
        <Field label="Username or email" autoComplete="username" {...form.field('usernameOrEmail')} />
        <Field label="Password" type="password" autoComplete="current-password" {...form.field('password')} />
        <button className="button" disabled={form.isSubmitting}>
          {form.isSubmitting ? 'Signing in…' : 'Sign in'}
        </button>
        <p>
          New customer? <Link to="/register">Create an account</Link>
        </p>
      </form>
    </main>
  );
}
