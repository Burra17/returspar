import { useQuery } from '@tanstack/react-query'
import { useAuth } from '../auth/auth'

// US-3.3: en rad per företag och månad (yyyy-MM), nyast först. Kunden får bara sitt eget företag.
export type SavedSteelRow = { customerName: string; month: string; kg: number }

export function useSavedSteel() {
  const { authFetch } = useAuth()
  return useQuery({
    queryKey: ['saved-steel'],
    queryFn: () => authFetch<SavedSteelRow[]>('/api/saved-steel'),
  })
}

// Samma texter för kunden och chefen.
export const savedSteelTexts = {
  error: 'Sparat stål kunde inte hämtas.',
  empty: 'Inget sparat stål än',
}
