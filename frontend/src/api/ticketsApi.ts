import type {
  AuthCredentialsInput,
  AuthUser,
  CreateTicketInput,
  CsrfTokenResponse,
  PagedResult,
  ProblemDetails,
  SuggestTicketInput,
  SuggestTicketResponse,
  Ticket,
  TicketListParams,
  TicketSummary,
  UpdateTicketInput,
} from '../types/ticket'

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '')

// Stored strictly in memory (never localStorage/sessionStorage).
let cachedCsrfToken: string | null = null

export class ApiRequestError extends Error {
  public readonly status: number
  public readonly fieldErrors: Record<string, string[]>

  constructor(
    message: string,
    status: number,
    fieldErrors: Record<string, string[]> = {},
  ) {
    super(message)
    this.name = 'ApiRequestError'
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

function buildUrl(path: string, query?: URLSearchParams): string {
  const queryString = query && query.toString() ? `?${query.toString()}` : ''
  return `${API_BASE_URL}${path}${queryString}`
}

async function parseErrorResponse(response: Response): Promise<ApiRequestError> {
  const fallback = `Request failed with status ${response.status}`
  try {
    const body = (await response.json()) as ProblemDetails
    const validationMessages = body.errors
      ? Object.values(body.errors).flat().filter(Boolean)
      : []
    const message =
      validationMessages[0] ?? body.detail ?? body.title ?? fallback
    return new ApiRequestError(message, response.status, body.errors ?? {})
  } catch {
    return new ApiRequestError(fallback, response.status)
  }
}

async function ensureCsrfToken(): Promise<string> {
  if (cachedCsrfToken) {
    return cachedCsrfToken
  }

  const response = await fetch(buildUrl('/api/auth/csrf'), {
    credentials: 'include',
    headers: { Accept: 'application/json' },
  })
  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  const data = (await response.json()) as CsrfTokenResponse
  cachedCsrfToken = data.csrf_token
  return cachedCsrfToken
}

async function request(
  path: string,
  init?: RequestInit,
  query?: URLSearchParams,
): Promise<Response> {
  const method = (init?.method ?? 'GET').toUpperCase()
  const isMutation =
    method === 'POST' ||
    method === 'PUT' ||
    method === 'PATCH' ||
    method === 'DELETE'

  const headers: Record<string, string> = {
    Accept: 'application/json',
    ...(init?.body ? { 'Content-Type': 'application/json' } : {}),
  }

  if (isMutation) {
    headers['X-XSRF-TOKEN'] = await ensureCsrfToken()
  }

  const response = await fetch(buildUrl(path, query), {
    ...init,
    credentials: 'include',
    headers: {
      ...headers,
      ...(init?.headers as Record<string, string> | undefined),
    },
  })

  if (!response.ok) {
    if (response.status === 400 && isMutation) {
      // Refresh CSRF token in case user identity changed.
      cachedCsrfToken = null
    }
    throw await parseErrorResponse(response)
  }

  return response
}

async function requestJson<T>(
  path: string,
  init?: RequestInit,
  query?: URLSearchParams,
): Promise<T> {
  const response = await request(path, init, query)
  return (await response.json()) as T
}

export async function getCurrentUser(
  signal?: AbortSignal,
): Promise<AuthUser | null> {
  const response = await fetch(buildUrl('/api/auth/me'), {
    signal,
    credentials: 'include',
    headers: { Accept: 'application/json' },
  })

  if (response.status === 401) {
    return null
  }
  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  return (await response.json()) as AuthUser
}

export async function registerUser(
  input: AuthCredentialsInput,
): Promise<AuthUser> {
  const user = await requestJson<AuthUser>('/api/auth/register', {
    method: 'POST',
    body: JSON.stringify(input),
  })
  // Identity changed -> invalidate cached CSRF token so next mutation gets a user-bound token.
  cachedCsrfToken = null
  return user
}

export async function loginUser(
  input: AuthCredentialsInput,
): Promise<AuthUser> {
  const user = await requestJson<AuthUser>('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify(input),
  })
  cachedCsrfToken = null
  return user
}

export async function logoutUser(): Promise<void> {
  await request('/api/auth/logout', { method: 'POST' })
  cachedCsrfToken = null
}

export async function listTickets(
  params: TicketListParams,
  signal?: AbortSignal,
): Promise<PagedResult<Ticket>> {
  const query = new URLSearchParams()
  if (params.status) {
    query.set('status', params.status)
  }
  if (params.search && params.search.trim()) {
    query.set('search', params.search.trim())
  }
  query.set('page', String(params.page))
  query.set('pageSize', String(params.pageSize))

  return requestJson<PagedResult<Ticket>>('/api/tickets', { signal }, query)
}

export async function getTicketSummary(
  signal?: AbortSignal,
): Promise<TicketSummary> {
  return requestJson<TicketSummary>('/api/tickets/summary', { signal })
}

export async function createTicket(input: CreateTicketInput): Promise<Ticket> {
  return requestJson<Ticket>('/api/tickets', {
    method: 'POST',
    body: JSON.stringify(input),
  })
}

export async function suggestTicket(
  input: SuggestTicketInput,
): Promise<SuggestTicketResponse> {
  return requestJson<SuggestTicketResponse>('/api/tickets/suggest', {
    method: 'POST',
    body: JSON.stringify(input),
  })
}

export async function patchTicket(
  id: number,
  input: UpdateTicketInput,
): Promise<Ticket> {
  return requestJson<Ticket>(`/api/tickets/${id}`, {
    method: 'PATCH',
    body: JSON.stringify(input),
  })
}

export async function deleteTicket(id: number): Promise<void> {
  await request(`/api/tickets/${id}`, { method: 'DELETE' })
}
