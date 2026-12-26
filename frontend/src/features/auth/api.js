import { api } from '../../shared/api/client';

export const login = (values) => api.post('/auth/login', values);
export const register = (values) => api.post('/auth/register', values);
