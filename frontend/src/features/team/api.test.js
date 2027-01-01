import { describe, expect, it } from 'vitest';
import { describeWorkload } from './api';

describe('describeWorkload', () => {
  it('mentions overdue tickets only when there are some', () => {
    expect(describeWorkload({ activeTickets: 0, overdue: 0 })).toBe('no active tickets');
    expect(describeWorkload({ activeTickets: 2, overdue: 0 })).toBe('2 active');
    expect(describeWorkload({ activeTickets: 3, overdue: 1 })).toBe('3 active, 1 overdue');
  });
});
