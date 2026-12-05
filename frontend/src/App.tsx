import { useCallback, useEffect, useState } from 'react'
import {
  createTicket,
  deleteTicket,
  getCurrentUser,
  getTicketSummary,
  listTickets,
  loginUser,
  logoutUser,
  patchTicket,
  registerUser,
} from './api/ticketsApi'
import { AuthPanel } from './components/AuthPanel'
import { CreateTicketForm } from './components/CreateTicketForm'
import { SummaryPanel } from './components/SummaryPanel'
import { TicketList } from './components/TicketList'
import type {
  AuthCredentialsInput,
  AuthUser,
  CreateTicketInput,
  PagedResult,
  Ticket,
  TicketStatus,
  TicketSummary,
} from './types/ticket'
import './App.css'

const PAGE_SIZE = 6

export default function App() {
  const [user, setUser] = useState<AuthUser | null>(null)
  const [authLoading, setAuthLoading] = useState(true)

  const [statusFilter, setStatusFilter] = useState<TicketStatus | ''>('')
  const [searchInput, setSearchInput] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [page, setPage] = useState(1)

  const [ticketsPage, setTicketsPage] = useState<PagedResult<Ticket> | null>(
    null,
  )
  const [summary, setSummary] = useState<TicketSummary | null>(null)
  const [listLoading, setListLoading] = useState(true)
  const [summaryLoading, setSummaryLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [busyTicketId, setBusyTicketId] = useState<number | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    setAuthLoading(true)
    void getCurrentUser(controller.signal)
      .then((currentUser) => {
        setUser(currentUser)
      })
      .catch((err) => {
        if (err instanceof DOMException && err.name === 'AbortError') {
          return
        }
        setUser(null)
      })
      .finally(() => {
        setAuthLoading(false)
      })
    return () => controller.abort()
  }, [])

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(searchInput)
      setPage(1)
    }, 250)
    return () => window.clearTimeout(timer)
  }, [searchInput])

  const loadTickets = useCallback(
    async (signal?: AbortSignal) => {
      setListLoading(true)
      try {
        const result = await listTickets(
          {
            status: statusFilter,
            search: debouncedSearch,
            page,
            pageSize: PAGE_SIZE,
          },
          signal,
        )
        setTicketsPage(result)
        setError(null)
      } catch (err) {
        if (err instanceof DOMException && err.name === 'AbortError') {
          return
        }
        setError(
          err instanceof Error ? err.message : 'Failed to load tickets.',
        )
      } finally {
        setListLoading(false)
      }
    },
    [statusFilter, debouncedSearch, page],
  )

  const loadSummary = useCallback(async (signal?: AbortSignal) => {
    setSummaryLoading(true)
    try {
      const data = await getTicketSummary(signal)
      setSummary(data)
    } catch (err) {
      if (err instanceof DOMException && err.name === 'AbortError') {
        return
      }
      setError((prev) =>
        prev ??
        (err instanceof Error ? err.message : 'Failed to load summary.'),
      )
    } finally {
      setSummaryLoading(false)
    }
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    void loadTickets(controller.signal)
    return () => controller.abort()
  }, [loadTickets])

  useEffect(() => {
    const controller = new AbortController()
    void loadSummary(controller.signal)
    return () => controller.abort()
  }, [loadSummary])

  async function refreshAll() {
    await Promise.all([loadTickets(), loadSummary()])
  }

  async function handleLogin(input: AuthCredentialsInput) {
    const signedIn = await loginUser(input)
    setUser(signedIn)
    setError(null)
  }

  async function handleRegister(input: AuthCredentialsInput) {
    const createdUser = await registerUser(input)
    setUser(createdUser)
    setError(null)
  }

  async function handleLogout() {
    await logoutUser()
    setUser(null)
    // Reload to clear all in-memory client state cleanly on sign-out.
    window.location.href = '/'
  }

  async function handleCreate(input: CreateTicketInput) {
    await createTicket(input)
    setPage(1)
    await Promise.all([loadTickets(), loadSummary()])
  }

  async function handleStatusChange(id: number, nextStatus: TicketStatus) {
    setBusyTicketId(id)
    setError(null)
    try {
      await patchTicket(id, { status: nextStatus })
      await refreshAll()
    } catch (err) {
      setError(
        err instanceof Error ? err.message : 'Failed to update ticket status.',
      )
    } finally {
      setBusyTicketId(null)
    }
  }

  async function handleDelete(id: number) {
    setBusyTicketId(id)
    setError(null)
    try {
      await deleteTicket(id)
      const currentItemsCount = ticketsPage?.items.length ?? 0
      if (currentItemsCount <= 1 && page > 1) {
        setPage((prev) => prev - 1)
        await loadSummary()
      } else {
        await refreshAll()
      }
    } catch (err) {
      setError(
        err instanceof Error ? err.message : 'Failed to delete ticket.',
      )
    } finally {
      setBusyTicketId(null)
    }
  }

  const canEdit = user !== null

  return (
    <div className="app-shell">
      <header className="app-header">
        <div>
          <h1>Support Ticket Tracker</h1>
          <p className="subtitle">
            Track, prioritize, and resolve customer issues
          </p>
        </div>
        <button
          type="button"
          className="btn-ghost"
          onClick={() => void refreshAll()}
          disabled={listLoading || summaryLoading}
        >
          {listLoading || summaryLoading ? 'Refreshing...' : 'Refresh'}
        </button>
      </header>

      <AuthPanel
        user={user}
        loading={authLoading}
        onLogin={handleLogin}
        onRegister={handleRegister}
        onLogout={handleLogout}
      />

      {error && (
        <div className="error-banner global-error" role="alert">
          <span>{error}</span>
          <button
            type="button"
            className="btn-ghost"
            onClick={() => void refreshAll()}
          >
            Retry
          </button>
        </div>
      )}

      <main className="layout-grid">
        <aside className="sidebar-column">
          <SummaryPanel summary={summary} loading={summaryLoading} />
          <CreateTicketForm canEdit={canEdit} onCreate={handleCreate} />
        </aside>

        <section className="card tickets-column" aria-label="Tickets">
          <div className="tickets-toolbar">
            <h2>Tickets</h2>

            <div className="filters">
              <div className="search-box">
                <label className="sr-only" htmlFor="ticket-search">
                  Search tickets by title
                </label>
                <input
                  id="ticket-search"
                  type="search"
                  value={searchInput}
                  placeholder="Search by title..."
                  onChange={(e) => setSearchInput(e.target.value)}
                />
              </div>

              <div className="status-filter">
                <label className="sr-only" htmlFor="status-filter">
                  Filter by status
                </label>
                <select
                  id="status-filter"
                  value={statusFilter}
                  onChange={(e) => {
                    setStatusFilter(e.target.value as TicketStatus | '')
                    setPage(1)
                  }}
                >
                  <option value="">All statuses</option>
                  <option value="open">Open</option>
                  <option value="in_progress">In Progress</option>
                  <option value="closed">Closed</option>
                </select>
              </div>
            </div>
          </div>

          <TicketList
            tickets={ticketsPage?.items ?? []}
            page={ticketsPage?.page ?? page}
            pageSize={PAGE_SIZE}
            totalPages={ticketsPage?.total_pages ?? 0}
            totalCount={ticketsPage?.total_count ?? 0}
            loading={listLoading}
            canEdit={canEdit}
            busyTicketId={busyTicketId}
            onStatusChange={handleStatusChange}
            onDelete={handleDelete}
            onPageChange={setPage}
          />
        </section>
      </main>
    </div>
  )
}
