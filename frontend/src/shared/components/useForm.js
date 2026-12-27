import { useState } from 'react';
import { ApiError, errorMessage } from '../api/client';

/**
 * Runs client-side checks first, then submits. Field errors from the server
 * appear next to the same inputs, because the server has the final say.
 */
export function useForm(options) {
  const [values, setValues] = useState(options.initial);
  const [errors, setErrors] = useState({});
  const [formError, setFormError] = useState();
  const [isSubmitting, setIsSubmitting] = useState(false);

  async function handleSubmit(event) {
    event.preventDefault();
    const found = options.validate(values);
    setErrors(found);
    setFormError(undefined);
    if (Object.keys(found).length > 0) return;

    setIsSubmitting(true);
    try {
      await options.submit(values);
    } catch (error) {
      const fieldErrors = error instanceof ApiError ? error.fieldErrors : {};
      const known = Object.fromEntries(Object.entries(fieldErrors).filter(([name]) => name in values));
      setErrors(known);
      if (Object.keys(known).length === 0) setFormError(errorMessage(error));
    } finally {
      setIsSubmitting(false);
    }
  }

  function field(name) {
    return {
      name,
      value: values[name],
      error: errors[name],
      onChange: (value) => {
        setValues((previous) => ({ ...previous, [name]: value }));
        setErrors((previous) => ({ ...previous, [name]: undefined }));
      },
    };
  }

  return { values, field, formError, isSubmitting, handleSubmit, reset: () => setValues(options.initial) };
}
