import { Navigate, Outlet } from 'react-router'
import { startPathFor, useAuth, type Role } from './auth'

// Skyddar vyerna i frontenden. Det riktiga skyddet är API:ts 401 och 403, det här styr bara användaren rätt.
export function RequireRole({ role }: { role: Role }) {
  const { session } = useAuth()

  if (!session) return <Navigate to="/login" replace />
  if (session.user.role !== role) return <Navigate to={startPathFor(session.user.role)} replace />

  return <Outlet />
}
