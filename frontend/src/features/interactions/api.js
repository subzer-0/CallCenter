import { api } from '../../shared/api/client';

export const interactionTypes = ['InboundCall', 'OutboundCallback', 'Email', 'InternalNote'];

export const getInteractions = (ticketId, signal) => api.get(`/tickets/${ticketId}/interactions`, signal);

export const addInteraction = (ticketId, values) =>
  api.post(`/tickets/${ticketId}/interactions`, {
    type: values.type,
    notes: values.notes,
    durationMinutes: values.durationMinutes.trim() ? Number(values.durationMinutes) : null,
    outcome: values.outcome.trim() || null,
  });
