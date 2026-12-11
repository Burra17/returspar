import { createContext, useContext } from 'react'

export type Role = 'Kund' | 'Tekniker' | 'Centrumchef'

export type CurrentUser = {
  id: string
  email: string
  role: Role
  customerId: number | null
  // Kundens företag, för headern (#87). Null för tekniker och centrumchef.
  customerName: string | null
}

export type Session = {
  user: CurrentUser
}

export type AuthContextValue = {
  session: Session | null
  // Sant medan appen försöker förnya en sparad inloggning efter en omladdning (US-4.2).
  restoring: boolean
  logIn: (email: string, password: string) => Promise<CurrentUser>
  // Loggar ut direkt i webbläsaren och ber API:t återkalla kedjan, utan att vänta på svaret (US-4.3).
  logOut: () => void
  // Anrop mot API:t med access token. Vid 401 förnyas token en gång och anropet görs om.
  authFetch: <T>(path: string, options?: { method?: string; body?: unknown }) => Promise<T>
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth måste användas inuti AuthProvider')
  return context
}

// Varje roll har sin startvy (US-4.1).
export function startPathFor(role: Role) {
  switch (role) {
    case 'Kund':
      return '/ordrar'
    case 'Tekniker':
      return '/arbetsko'
    case 'Centrumchef':
      return '/oversikt'
  }
}
