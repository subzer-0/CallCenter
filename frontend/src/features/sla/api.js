import { api } from '../../shared/api/client';

export const getSlaSummary = (signal) => api.get('/sla/summary', signal);
