import { Navigate, Route, Routes } from 'react-router';
import { AuditPage } from '../features/audit/AuditPage';
import { useAuth } from '../features/auth/AuthContext';
import { LoginPage } from '../features/auth/LoginPage';
import { RegisterPage } from '../features/auth/RegisterPage';
import { SlaPage } from '../features/sla/SlaPage';
import { TeamPage } from '../features/team/TeamPage';
import { NewTicketPage } from '../features/tickets/NewTicketPage';
import { TicketDetailPage } from '../features/tickets/TicketDetailPage';
import { TicketListPage } from '../features/tickets/TicketListPage';
import { Empty } from '../shared/components/States';
import { Layout } from './Layout';

/** Each role gets only its own routes. This is for convenience; the API enforces access. */
export function App() {
  const { user } = useAuth();

  if (!user) {
    return (
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route path="*" element={<Navigate to="/login" replace />} />
      </Routes>
    );
  }

  const home = user.role === 'Agent' ? '/queue' : '/tickets';
  return (
    <Routes>
      <Route element={<Layout />}>
        {user.role === 'Customer' && (
          <>
            <Route path="/tickets" element={<TicketListPage key="own" title="My tickets" subtitle="Everything you have raised, newest first." />} />
            <Route path="/tickets/new" element={<NewTicketPage />} />
          </>
        )}
        {user.role === 'Agent' && (
          <>
            <Route
              path="/queue"
              element={<TicketListPage key="queue" title="Unassigned queue" subtitle="Waiting for an agent. Open one to claim it." fixed={{ unassigned: true }} />}
            />
            <Route
              path="/tickets"
              element={<TicketListPage key="mine" title="My tickets" subtitle="The tickets assigned to you." fixed={{ assignedAgentId: user.id }} />}
            />
          </>
        )}
        {user.role === 'Admin' && (
          <>
            <Route path="/tickets" element={<TicketListPage key="all" title="All tickets" subtitle="Every ticket in the center, newest first." />} />
            <Route path="/sla" element={<SlaPage />} />
            <Route path="/team" element={<TeamPage />} />
            <Route path="/audit" element={<AuditPage />} />
          </>
        )}
        <Route path="/tickets/:id" element={<TicketDetailPage />} />
        {['/', '/login', '/register'].map((path) => (
          <Route key={path} path={path} element={<Navigate to={home} replace />} />
        ))}
        <Route path="*" element={<Empty title="Page not found">Use the menu to find your way back.</Empty>} />
      </Route>
    </Routes>
  );
}
