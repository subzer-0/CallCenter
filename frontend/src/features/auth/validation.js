export function validateLogin(values) {
  const errors = {};
  if (!values.username.trim()) errors.username = 'Enter your username.';
  if (!values.password) errors.password = 'Enter your password.';
  return errors;
}

export function validateRegister(values) {
  const errors = {};
  const fullName = values.fullName.trim();
  if (fullName.length < 2 || fullName.length > 160) errors.fullName = 'Use 2 to 160 characters.';
  if (!/^[a-zA-Z0-9._@-]{3,50}$/.test(values.username))
    errors.username = 'Use 3 to 50 letters, numbers, dots, dashes, underscores or @.';
  if (values.password.length < 12 || values.password.length > 200) errors.password = 'Use at least 12 characters.';
  return errors;
}
