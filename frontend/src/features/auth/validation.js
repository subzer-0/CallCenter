export function validateLogin(values) {
  const errors = {};
  if (!values.usernameOrEmail.trim()) errors.usernameOrEmail = 'Enter your username or email.';
  if (!values.password) errors.password = 'Enter your password.';
  return errors;
}

export function validateRegister(values) {
  const errors = {};
  if (!values.fullName.trim()) errors.fullName = 'Enter your full name.';
  if (!/^[a-zA-Z0-9._-]{3,50}$/.test(values.username))
    errors.username = 'Use 3 to 50 letters, numbers, dots, dashes or underscores.';
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(values.email)) errors.email = 'Enter a valid email address.';
  if (values.password.length < 8 || !/[a-zA-Z]/.test(values.password) || !/\d/.test(values.password))
    errors.password = 'Use at least 8 characters, with a letter and a number.';
  return errors;
}
