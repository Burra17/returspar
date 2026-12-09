import { Outlet } from 'react-router'
import { useAuth } from './auth'

// Sidhuvudet för alla inloggade vyer (05 – Design: "Alla vyer (toppen)"). Ligger runt RequireRole, så
// sidhuvudet visas bara när någon är inloggad. Annars skickar RequireRole vidare till inloggningen.
export function AppLayout() {
  const { session, logOut } = useAuth()

  return (
    <>
      {session && (
        <header className="app-header">
          <strong>Returspår</strong>
          <span>{session.user.email}</span>
          <span>{session.user.role}</span>
          <button type="button" onClick={logOut}>
            Logga ut
          </button>
        </header>
      )}
      <Outlet />
    </>
  )
}
