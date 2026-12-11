// API:ts adress bakas in när appen byggs (VITE_API_URL). Lokalt: frontend/.env.development.
const baseUrl = import.meta.env.VITE_API_URL ?? ''

// API:t på Render somnar efter 15 minuter utan trafik och tar upp till en minut att väcka. Inloggningen
// väcker det medan användaren skriver (#87). Svaret och eventuella fel spelar ingen roll.
export function wakeApi() {
  fetch(`${baseUrl}/health`).catch(() => {})
}

// Felen per fält från ValidationProblemDetails, till exempel { 'bearings[1].serialNumber': ['...'] }.
export type FieldErrors = Record<string, string[]>

// Ett fel från API:t, med statuskod, förklaringen (detail) och felen per fält om de finns.
export class ApiError extends Error {
  readonly status: number
  readonly detail: string | undefined
  readonly errors: FieldErrors

  constructor(status: number, detail: string | undefined, errors: FieldErrors = {}) {
    super(detail ?? `Anropet misslyckades (${status})`)
    this.status = status
    this.detail = detail
    this.errors = errors
  }
}

export async function apiFetch<T>(
  path: string,
  options: { method?: string; body?: unknown; token?: string } = {},
) {
  const headers: Record<string, string> = {}
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'
  if (options.token) headers.Authorization = `Bearer ${options.token}`

  const response = await fetch(`${baseUrl}${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  })

  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new ApiError(response.status, problem?.detail ?? undefined, problem?.errors ?? {})
  }

  // 204 No Content har ingen body att läsa.
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

// Text för användaren när ett anrop misslyckas. Serverns förklaring visas bara för fel i anropet (4xx).
export function errorMessage(error: Error) {
  if (error instanceof ApiError) {
    if (error.status < 500 && error.detail) return error.detail
    return 'Något gick fel. Försök igen.'
  }
  return 'Kunde inte nå servern. Försök igen om en stund.'
}
