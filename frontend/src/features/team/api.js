import { api } from '../../shared/api/client';

export const getAgents = (signal) => api.get('/agents', signal);
export const createAgent = (values) => api.post('/agents', values);
export const deactivateAgent = (id) => api.post(`/agents/${id}/deactivate`);
export const reactivateAgent = (id) => api.post(`/agents/${id}/reactivate`);

/** "3 active, 1 overdue", so an admin can see who has room before assigning a ticket. */
export function describeWorkload({ activeTickets, overdue }) {
  if (activeTickets === 0) return 'no active tickets';
  return overdue > 0 ? `${activeTickets} active, ${overdue} overdue` : `${activeTickets} active`;
}
