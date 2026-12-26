import { api, toQueryString } from '../../shared/api/client';

export const auditActions = [
  'Created',
  'StatusChanged',
  'Reopened',
  'Assigned',
  'Reassigned',
  'PriorityEscalated',
  'PriorityLowered',
  'SlaBreached',
];

export const searchAudit = (filter, signal) =>
  api.get(`/audit-logs${toQueryString({ ...filter, pageSize: 20 })}`, signal);
