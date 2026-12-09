// API:ts adress bakas in när appen byggs (VITE_API_URL). Lokalt: frontend/.env.development.
const baseUrl = import.meta.env.VITE_API_URL ?? ''

// Ett fel från API:t, med statuskod och förklaringen (detail) från ProblemDetails om den finns.
export class ApiError extends Error {
  readonly status: number
  readonly detail: string | undefined

  constructor(status: number, detail: string | undefined) {
    super(detail ?? `Anropet misslyckades (${status})`)
    this.status = status
    this.detail = detail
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
    throw new ApiError(response.status, problem?.detail ?? undefined)
  }

  // 204 No Content har ingen body att läsa.
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}
