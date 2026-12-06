export type TicketStatus = 'open' | 'in_progress' | 'closed'

export type TicketPriority = 'low' | 'medium' | 'high'

export interface Ticket {
  id: number
  title: string
  description: string | null
  status: TicketStatus
  priority: TicketPriority
  created_at: string
  updated_at: string
}

export interface PagedResult<T> {
  items: T[]
  page: number
  page_size: number
  total_count: number
  total_pages: number
}

export interface StatusCounts {
  open: number
  in_progress: number
  closed: number
}

export interface PriorityCounts {
  low: number
  medium: number
  high: number
}

export interface TicketSummary {
  total: number
  by_status: StatusCounts
  by_priority: PriorityCounts
}

export interface CreateTicketInput {
  title: string
  description: string | null
  status: TicketStatus
  priority: TicketPriority
}

export interface UpdateTicketInput {
  title?: string
  description?: string | null
  status?: TicketStatus
  priority?: TicketPriority
}

export interface TicketListParams {
  status?: TicketStatus | ''
  search?: string
  page: number
  pageSize: number
}

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  errors?: Record<string, string[]>
}

export interface AuthUser {
  id: number
  username: string
  role: string
  expires_at?: string | null
}

export interface AuthCredentialsInput {
  username: string
  password: string
}

export interface CsrfTokenResponse {
  csrf_token: string
}

export interface SuggestTicketInput {
  title: string
  description: string | null
}

export interface SuggestTicketResponse {
  priority: TicketPriority
  summary: string
  source: 'llm' | 'fallback' | string
}
