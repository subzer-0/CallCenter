import { api, toQueryString } from '../../shared/api/client';

export const statuses = ['Open', 'InProgress', 'Escalated', 'Resolved', 'Closed'];
export const priorities = ['Low', 'Medium', 'High', 'Critical'];
export const categories = ['Billing', 'Technical', 'GeneralInquiry'];

export const searchTickets = (filter, signal) => api.get(`/tickets${toQueryString({ ...filter })}`, signal);
export const getTicket = (id, signal) => api.get(`/tickets/${id}`, signal);
export const getHistory = (id, signal) => api.get(`/tickets/${id}/history`, signal);
export const getAgents = (signal) => api.get('/agents', signal);

export const createTicket = (values) =>
  api.post('/tickets', { ...values, customerReference: values.customerReference.trim() || null });
export const claimTicket = (id) => api.post(`/tickets/${id}/claim`);
export const assignTicket = (id, agentId) => api.put(`/tickets/${id}/assignee`, { agentId });
export const changeStatus = (id, status) => api.put(`/tickets/${id}/status`, { status });
export const changePriority = (id, priority) => api.put(`/tickets/${id}/priority`, { priority });
export const reopenTicket = (id) => api.post(`/tickets/${id}/reopen`);
