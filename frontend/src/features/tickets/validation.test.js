import { describe, expect, it } from 'vitest';
import { validateRegister } from '../auth/validation';
import { validateNewTicket } from './validation';

const valid = {
  subject: 'Charged twice',
  description: 'My invoice shows two charges.',
  customerPhone: '+254 700 000 001',
  customerReference: '',
  category: 'Billing',
  priority: 'High',
};

describe('form validation', () => {
  it('accepts a complete ticket', () => {
    expect(validateNewTicket(valid)).toEqual({});
  });

  it('reports each invalid ticket field', () => {
    const errors = validateNewTicket({ ...valid, subject: '   ', customerPhone: 'abc', category: '' });
    expect(Object.keys(errors).sort()).toEqual(['category', 'customerPhone', 'subject']);
  });

  it('rejects a weak password', () => {
    const errors = validateRegister({ fullName: 'A B', username: 'a.b', email: 'a@b.co', password: 'password' });
    expect(Object.keys(errors)).toEqual(['password']);
  });
});
