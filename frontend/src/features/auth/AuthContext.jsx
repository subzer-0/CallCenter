import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { setAccessToken, setSessionExpiredHandler } from '../../shared/api/client';

const storageKey = 'call-center-session';
const AuthContext = createContext(null);

/** sessionStorage survives a refresh but is cleared when the tab closes. */
function readSession() {
  try {
    const session = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null');
    return session && new Date(session.expiresAtUtc) > new Date() ? session : null;
  } catch {
    return null;
  }
}

export function AuthProvider({ children }) {
  const [session, setSession] = useState(() => {
    const saved = readSession();
    setAccessToken(saved?.accessToken ?? null);
    return saved;
  });

  const auth = useMemo(
    () => ({
      user: session?.user ?? null,
      signIn: (next) => {
        sessionStorage.setItem(storageKey, JSON.stringify(next));
        setAccessToken(next.accessToken);
        setSession(next);
      },
      signOut: () => {
        sessionStorage.removeItem(storageKey);
        setAccessToken(null);
        setSession(null);
      },
    }),
    [session],
  );

  useEffect(() => setSessionExpiredHandler(auth.signOut), [auth]);

  return <AuthContext value={auth}>{children}</AuthContext>;
}

export function useAuth() {
  const auth = useContext(AuthContext);
  if (!auth) throw new Error('useAuth must be used inside AuthProvider.');
  return auth;
}

/** For screens inside Layout, where a user is always signed in. */
export function useUser() {
  const { user } = useAuth();
  if (!user) throw new Error('useUser needs a signed-in user.');
  return user;
}
