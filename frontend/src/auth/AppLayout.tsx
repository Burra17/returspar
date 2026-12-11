import { Link, Outlet } from 'react-router'
import { startPathFor, useAuth } from './auth'

// Sidhuvudet för alla inloggade vyer (05 – Design: "Alla vyer (toppen)"). Ligger runt RequireRole, så
// sidhuvudet visas bara när någon är inloggad. Annars skickar RequireRole vidare till inloggningen.
export function AppLayout() {
  const { session, logOut } = useAuth()

  return (
    <>
      {session && (
        <header className="app-header">
          <Link to={startPathFor(session.user.role)} className="app-name">
            Returspår
          </Link>
          <div className="app-user">
            {session.user.customerName && <strong>{session.user.customerName}</strong>}
            <span>{session.user.email}</span>
            <span className="app-role">{session.user.role}</span>
            <button type="button" className="button-secondary" onClick={logOut}>
              Logga ut
            </button>
          </div>
        </header>
      )}
      <Outlet />
    </>
  )
}
