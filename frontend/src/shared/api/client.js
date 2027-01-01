/** Every failed request becomes one of these, so screens handle errors the same way. */
export class ApiError extends Error {
  constructor(status, message, fieldErrors = {}) {
    super(message);
    this.status = status;
    this.fieldErrors = fieldErrors;
    this.name = 'ApiError';
  }
}

let accessToken = null;
let onSessionExpired = () => {};

export function setAccessToken(token) {
  accessToken = token;
}

export function setSessionExpiredHandler(handler) {
  onSessionExpired = handler;
}

/** Builds "?a=1&b=2" and skips empty values. */
export function toQueryString(params) {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== null && value !== undefined && value !== '') search.set(key, String(value));
  }
  const text = search.toString();
  return text ? `?${text}` : '';
}

async function request(method, path, body, signal) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const sentToken = accessToken;
  if (sentToken) headers.Authorization = `Bearer ${sentToken}`;

  let response;
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal,
    });
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new ApiError(0, 'Cannot reach the server. Check your connection and try again.');
  }

  if (!response.ok) {
    // A 401 without a token is a failed login. With a token, the session has ended.
    if (response.status === 401 && sentToken && sentToken === accessToken) onSessionExpired();
    throw await toApiError(response);
  }
  return response.status === 204 ? undefined : await response.json();
}

/** Reads the ProblemDetails JSON that ASP.NET Core returns for errors. */
async function toApiError(response) {
  const problem = await response.json().catch(() => null);
  const fieldErrors = {};
  for (const [name, messages] of Object.entries(problem?.errors ?? {})) {
    const first = Array.isArray(messages) ? messages[0] : messages;
    fieldErrors[name.charAt(0).toLowerCase() + name.slice(1)] = String(first);
  }
  let message = problem?.detail ?? problem?.title ?? defaultMessage(response.status);
  // Support staff can find the error in the server's log with this.
  const requestId = response.headers.get('X-Request-Id');
  if (response.status >= 500 && requestId) message += ` (Reference: ${requestId})`;
  return new ApiError(response.status, message, fieldErrors);
}

function defaultMessage(status) {
  if (status === 403) return 'You do not have access to this.';
  if (status === 404) return 'This item was not found.';
  if (status === 429) return 'Too many attempts. Wait a minute and try again.';
  return 'Something went wrong on the server. Try again.';
}

export const api = {
  get: (path, signal) => request('GET', path, undefined, signal),
  post: (path, body) => request('POST', path, body),
  put: (path, body) => request('PUT', path, body),
};

export function errorMessage(error) {
  return error instanceof ApiError ? error.message : 'Something went wrong. Try again.';
}
