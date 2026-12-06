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
import { CreateTicketForm } from './components/CreateTicketForm'
import { LoginPage } from './components/LoginPage'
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

const DEFAULT_PAGE_SIZE = 5

export default function App() {
  const [user, setUser] = useState<AuthUser | null>(null)
  const [authLoading, setAuthLoading] = useState(true)
  const [viewMode, setViewMode] = useState<'auto' | 'login' | 'board'>(() =>
    window.location.pathname === '/login' ? 'login' : 'auto',
  )

  const [statusFilter, setStatusFilter] = useState<TicketStatus | ''>('')
  const [searchInput, setSearchInput] = useState('')
  const [debouncedSearch, setDebouncedSearch] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)

  const [ticketsPage, setTicketsPage] = useState<PagedResult<Ticket> | null>(
    null,
  )
  const [summary, setSummary] = useState<TicketSummary | null>(null)
  const [listLoading, setListLoading] = useState(true)
  const [summaryLoading, setSummaryLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [busyTicketId, setBusyTicketId] = useState<number | null>(null)

  useEffect(() => {
    const onPopState = () => {
      setViewMode(window.location.pathname === '/login' ? 'login' : 'auto')
    }
    window.addEventListener('popstate', onPopState)
    return () => window.removeEventListener('popstate', onPopState)
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    setAuthLoading(true)
    void getCurrentUser(controller.signal)
      .then((currentUser) => {
        setUser(currentUser)
        if (currentUser && window.location.pathname === '/login') {
          window.history.replaceState(null, '', '/')
          setViewMode('board')
        }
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
            pageSize,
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
    [statusFilter, debouncedSearch, page, pageSize],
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

  const showLoginScreen =
    !authLoading && user === null && viewMode !== 'board'

  useEffect(() => {
    if (showLoginScreen || authLoading) {
      return
    }
    const controller = new AbortController()
    void loadTickets(controller.signal)
    return () => controller.abort()
  }, [showLoginScreen, authLoading, loadTickets])

  useEffect(() => {
    if (showLoginScreen || authLoading) {
      return
    }
    const controller = new AbortController()
    void loadSummary(controller.signal)
    return () => controller.abort()
  }, [showLoginScreen, authLoading, loadSummary])

  function navigateTo(nextPath: '/' | '/login', nextMode: 'login' | 'board') {
    if (window.location.pathname !== nextPath) {
      window.history.pushState(null, '', nextPath)
    }
    setViewMode(nextMode)
  }

  async function refreshAll() {
    await Promise.all([loadTickets(), loadSummary()])
  }

  async function handleLogin(input: AuthCredentialsInput) {
    const signedIn = await loginUser(input)
    setUser(signedIn)
    setError(null)
    navigateTo('/', 'board')
  }

  async function handleRegister(input: AuthCredentialsInput) {
    const createdUser = await registerUser(input)
    setUser(createdUser)
    setError(null)
    navigateTo('/', 'board')
  }

  async function handleLogout() {
    await logoutUser()
    setUser(null)
    // Reload to clear all in-memory client state cleanly on sign-out.
    window.location.href = '/login'
  }

  async function handleCreate(input: CreateTicketInput) {
    await createTicket(input)
    if (page !== 1) {
      setPage(1)
      await loadSummary()
    } else {
      await Promise.all([loadTickets(), loadSummary()])
    }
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

  if (authLoading) {
    return (
      <div className="login-page">
        <div className="card loading-card" role="status">
          Checking session...
        </div>
      </div>
    )
  }

  if (showLoginScreen) {
    return (
      <LoginPage
        onLogin={handleLogin}
        onRegister={handleRegister}
        onContinueReadOnly={() => navigateTo('/', 'board')}
      />
    )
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

        <div className="header-actions">
          <button
            type="button"
            className="btn-ghost"
            onClick={() => void refreshAll()}
            disabled={listLoading || summaryLoading}
          >
            {listLoading || summaryLoading ? 'Refreshing...' : 'Refresh'}
          </button>

          {user ? (
            <div className="user-pill">
              <span className="auth-status-dot" aria-hidden="true" />
              <span className="user-name">@{user.username}</span>
              <button
                type="button"
                className="btn-ghost btn-compact"
                onClick={() => void handleLogout()}
              >
                Sign Out
              </button>
            </div>
          ) : (
            <button
              type="button"
              className="btn-primary"
              onClick={() => navigateTo('/login', 'login')}
            >
              Sign In
            </button>
          )}
        </div>
      </header>

      {!user && (
        <div className="readonly-banner">
          <span>
            You are browsing in <strong>read-only mode</strong>. Sign in to
            create, update, or delete tickets.
          </span>
          <button
            type="button"
            className="btn-primary btn-compact"
            onClick={() => navigateTo('/login', 'login')}
          >
            Sign In / Register
          </button>
        </div>
      )}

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
                  onChange={(e) => {
                    setSearchInput(e.target.value)
                    setPage(1)
                  }}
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
            pageSize={pageSize}
            totalPages={ticketsPage?.total_pages ?? 0}
            totalCount={ticketsPage?.total_count ?? 0}
            loading={listLoading}
            canEdit={canEdit}
            busyTicketId={busyTicketId}
            onStatusChange={handleStatusChange}
            onDelete={handleDelete}
            onPageChange={setPage}
            onPageSizeChange={(nextSize) => {
              setPageSize(nextSize)
              setPage(1)
            }}
          />
        </section>
      </main>
    </div>
  )
}
