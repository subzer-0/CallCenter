import { Link } from 'react-router';
import { Field } from '../../shared/components/Field';
import { useForm } from '../../shared/components/useForm';
import { register } from './api';
import { useAuth } from './AuthContext';
import { AuthLayout } from './AuthLayout';
import { validateRegister } from './validation';

export function RegisterPage() {
  const { signIn } = useAuth();
  const form = useForm({
    initial: { fullName: '', username: '', password: '' },
    validate: validateRegister,
    submit: async (values) => signIn(await register(values)),
  });

  return (
    <AuthLayout>
      <form className="stack" onSubmit={form.handleSubmit} noValidate>
        <div>
          <h1>Create your account</h1>
          <p className="muted">For customers who want to raise and follow tickets.</p>
        </div>
        {form.formError && (
          <p className="notice error" role="alert">
            {form.formError}
          </p>
        )}
        <Field label="Full name" autoComplete="name" {...form.field('fullName')} />
        <Field label="Username" autoComplete="username" autoCapitalize="none" spellCheck={false} {...form.field('username')} />
        <Field
          label="Password"
          type="password"
          autoComplete="new-password"
          hint="At least 12 characters."
          {...form.field('password')}
        />
        <button className="button" disabled={form.isSubmitting}>
          {form.isSubmitting ? 'Creating account…' : 'Create account'}
        </button>
        <p>
          Already registered? <Link to="/login">Sign in</Link>
        </p>
      </form>
    </AuthLayout>
  );
}
