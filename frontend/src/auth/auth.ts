import { createContext, useContext } from 'react'

export type Role = 'Kund' | 'Tekniker' | 'Centrumchef'

export type CurrentUser = {
  id: string
  email: string
  role: Role
  customerId: number | null
}

export type Session = {
  user: CurrentUser
  accessToken: string
}

export type AuthContextValue = {
  session: Session | null
  logIn: (email: string, password: string) => Promise<CurrentUser>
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
