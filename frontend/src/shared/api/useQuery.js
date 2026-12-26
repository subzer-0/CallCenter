import { useCallback, useEffect, useState } from 'react';
import { errorMessage } from './client';

/**
 * Loads data when `key` changes. The key must include everything the request depends on.
 * An old request is cancelled, so a slow response can never replace a newer one.
 */
export function useQuery(key, load) {
  const [state, setState] = useState({ key });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    load(controller.signal).then(
      (data) => !controller.signal.aborted && setState({ key, data }),
      (error) => !controller.signal.aborted && setState({ key, error: errorMessage(error) }),
    );
    return () => controller.abort();
    // `load` is a new function on every render, so `key` stands in for it.
  }, [key, attempt]);

  const current = state.key === key ? state : { key };
  const reload = useCallback(() => {
    setState((previous) => ({ ...previous, error: undefined }));
    setAttempt((value) => value + 1);
  }, []);
  const setData = useCallback((data) => setState({ key, data }), [key]);

  return {
    data: current.data,
    error: current.error,
    isLoading: current.data === undefined && current.error === undefined,
    reload,
    setData,
  };
}
