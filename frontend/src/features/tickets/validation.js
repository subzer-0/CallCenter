export function validateNewTicket(values) {
  const errors = {};
  const subject = values.subject.trim();
  const description = values.description.trim();
  if (subject.length < 5 || subject.length > 200) errors.subject = 'Use 5 to 200 characters.';
  if (description.length < 10 || description.length > 4000) errors.description = 'Use 10 to 4,000 characters.';
  if (!/^\+?[0-9 ()-]{7,20}$/.test(values.customerPhone.trim())) errors.customerPhone = 'Enter a valid phone number.';
  if (values.customerReference.trim().length > 50) errors.customerReference = 'Use 50 characters or fewer.';
  if (!values.category) errors.category = 'Choose a category.';
  if (!values.priority) errors.priority = 'Choose a priority.';
  return errors;
}
