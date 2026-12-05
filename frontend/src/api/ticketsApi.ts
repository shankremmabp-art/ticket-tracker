import type {
  CreateTicketInput,
  PagedResult,
  ProblemDetails,
  Ticket,
  TicketListParams,
  TicketSummary,
  UpdateTicketInput,
} from '../types/ticket'

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '')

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

async function requestJson<T>(
  path: string,
  init?: RequestInit,
  query?: URLSearchParams,
): Promise<T> {
  const response = await fetch(buildUrl(path, query), {
    ...init,
    headers: {
      Accept: 'application/json',
      ...(init?.body ? { 'Content-Type': 'application/json' } : {}),
      ...init?.headers,
    },
  })

  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  return (await response.json()) as T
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
  const response = await fetch(buildUrl(`/api/tickets/${id}`), {
    method: 'DELETE',
    headers: { Accept: 'application/json' },
  })

  if (!response.ok) {
    throw await parseErrorResponse(response)
  }
}
