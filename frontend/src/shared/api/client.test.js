import { afterEach, describe, expect, it, vi } from 'vitest';
import { api, ApiError, setAccessToken, setSessionExpiredHandler, toQueryString } from './client';

function respondWith(status, body, headers) {
  const fetchMock = vi.fn(async (_url, _init) => new Response(JSON.stringify(body), { status, headers }));
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

afterEach(() => {
  vi.unstubAllGlobals();
  setAccessToken(null);
  setSessionExpiredHandler(() => {});
});

describe('api client', () => {
  it('sends the token when signed in', async () => {
    const fetchMock = respondWith(200, { ok: true });
    setAccessToken('abc');
    await api.get('/tickets');
    expect(fetchMock.mock.calls[0][1].headers).toMatchObject({ Authorization: 'Bearer abc' });
  });

  it('turns validation problems into field errors', async () => {
    respondWith(400, { title: 'Invalid', errors: { Subject: ['Subject is required.'] } });
    const error = await api.post('/tickets', {}).catch((e) => e);
    expect(error).toBeInstanceOf(ApiError);
    expect(error.fieldErrors).toEqual({ subject: 'Subject is required.' });
  });

  it('ends the session on 401 only when a token was sent', async () => {
    const expired = vi.fn();
    setSessionExpiredHandler(expired);
    respondWith(401, { title: 'Unauthorized' });

    await api.post('/auth/login', {}).catch(() => {});
    expect(expired).not.toHaveBeenCalled();

    setAccessToken('old');
    await api.get('/tickets').catch(() => {});
    expect(expired).toHaveBeenCalledOnce();
  });

  it('shows the request ID only for server errors', async () => {
    respondWith(500, { detail: 'An unexpected error occurred.' }, { 'X-Request-Id': 'abc:1' });
    expect((await api.get('/tickets').catch((e) => e)).message).toBe('An unexpected error occurred. (Reference: abc:1)');

    respondWith(409, { detail: 'Already claimed.' }, { 'X-Request-Id': 'abc:2' });
    expect((await api.get('/tickets').catch((e) => e)).message).toBe('Already claimed.');
  });

  it('skips empty query values', () => {
    expect(toQueryString({ status: 'Open', category: '', page: 2, sla: undefined })).toBe('?status=Open&page=2');
  });
});
