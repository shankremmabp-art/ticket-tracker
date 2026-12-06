import { useState } from 'react'
import type { Ticket, TicketStatus } from '../types/ticket'

interface TicketListProps {
  tickets: Ticket[]
  page: number
  pageSize: number
  totalPages: number
  totalCount: number
  loading: boolean
  canEdit: boolean
  busyTicketId: number | null
  onStatusChange: (id: number, nextStatus: TicketStatus) => Promise<void>
  onDelete: (id: number) => Promise<void>
  onPageChange: (nextPage: number) => void
  onPageSizeChange: (nextPageSize: number) => void
}

const PRIORITY_LABELS: Record<Ticket['priority'], string> = {
  low: 'Low',
  medium: 'Medium',
  high: 'High',
}

const STATUS_LABELS: Record<TicketStatus, string> = {
  open: 'Open',
  in_progress: 'In Progress',
  closed: 'Closed',
}

function formatDate(isoString: string): string {
  const date = new Date(isoString)
  if (Number.isNaN(date.getTime())) {
    return isoString
  }
  return date.toLocaleString(undefined, {
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

export function TicketList({
  tickets,
  page,
  pageSize,
  totalPages,
  totalCount,
  loading,
  canEdit,
  busyTicketId,
  onStatusChange,
  onDelete,
  onPageChange,
  onPageSizeChange,
}: TicketListProps) {
  const [confirmDeleteId, setConfirmDeleteId] = useState<number | null>(null)

  if (loading && tickets.length === 0) {
    return (
      <div className="state-box" role="status">
        Loading tickets...
      </div>
    )
  }

  if (!loading && tickets.length === 0) {
    return (
      <div className="state-box">
        No tickets match the current filter. Create a ticket or adjust your
        search.
      </div>
    )
  }

  return (
    <div className="ticket-list-wrapper">
      <ul className="ticket-list" aria-busy={loading}>
        {tickets.map((ticket, index) => {
          const serialNumber = (page - 1) * pageSize + index + 1
          const isBusy = busyTicketId === ticket.id
          const isConfirmingDelete = confirmDeleteId === ticket.id

          return (
            <li key={ticket.id} className="ticket-item">
              <div className="ticket-main">
                <div className="ticket-title-row">
                  <span
                    className="ticket-id"
                    title={`Database ID: ${ticket.id}`}
                  >
                    #{serialNumber}
                  </span>
                  <h3 className="ticket-title">{ticket.title}</h3>
                  <span className={`badge priority-${ticket.priority}`}>
                    {PRIORITY_LABELS[ticket.priority]}
                  </span>
                </div>

                {ticket.description && (
                  <p className="ticket-description">{ticket.description}</p>
                )}

                <p className="ticket-dates">
                  Created {formatDate(ticket.created_at)} · Updated{' '}
                  {formatDate(ticket.updated_at)}
                </p>
              </div>

              <div className="ticket-actions">
                {canEdit ? (
                  <>
                    <label className="sr-only" htmlFor={`status-${ticket.id}`}>
                      Status for ticket {serialNumber}
                    </label>
                    <select
                      id={`status-${ticket.id}`}
                      className={`status-select status-${ticket.status}`}
                      value={ticket.status}
                      disabled={isBusy}
                      onChange={(e) => {
                        void onStatusChange(
                          ticket.id,
                          e.target.value as TicketStatus,
                        )
                      }}
                    >
                      <option value="open">Open</option>
                      <option value="in_progress">In Progress</option>
                      <option value="closed">Closed</option>
                    </select>

                    {isConfirmingDelete ? (
                      <div className="confirm-group">
                        <button
                          type="button"
                          className="btn-danger"
                          disabled={isBusy}
                          onClick={() => {
                            setConfirmDeleteId(null)
                            void onDelete(ticket.id)
                          }}
                        >
                          {isBusy ? 'Deleting...' : 'Confirm'}
                        </button>
                        <button
                          type="button"
                          className="btn-ghost"
                          disabled={isBusy}
                          onClick={() => setConfirmDeleteId(null)}
                        >
                          Cancel
                        </button>
                      </div>
                    ) : (
                      <button
                        type="button"
                        className="btn-ghost-danger"
                        disabled={isBusy}
                        onClick={() => setConfirmDeleteId(ticket.id)}
                      >
                        Delete
                      </button>
                    )}
                  </>
                ) : (
                  <span className={`badge status-pill status-${ticket.status}`}>
                    {STATUS_LABELS[ticket.status]}
                  </span>
                )}
              </div>
            </li>
          )
        })}
      </ul>

      <div className="pagination">
        <div className="pagination-meta">
          <span className="muted">
            Showing {tickets.length} of {totalCount} ticket
            {totalCount === 1 ? '' : 's'}
          </span>
          <label className="sr-only" htmlFor="page-size-select">
            Tickets per page
          </label>
          <select
            id="page-size-select"
            className="page-size-select"
            value={pageSize}
            disabled={loading}
            onChange={(e) => onPageSizeChange(Number(e.target.value))}
          >
            <option value={5}>5 / page</option>
            <option value={10}>10 / page</option>
            <option value={20}>20 / page</option>
          </select>
        </div>
        <div className="pagination-controls">
          <button
            type="button"
            className="btn-ghost"
            disabled={loading || page <= 1}
            onClick={() => onPageChange(page - 1)}
          >
            Previous
          </button>
          <span className="page-indicator">
            Page {page} of {Math.max(totalPages, 1)}
          </span>
          <button
            type="button"
            className="btn-ghost"
            disabled={loading || page >= totalPages}
            onClick={() => onPageChange(page + 1)}
          >
            Next
          </button>
        </div>
      </div>
    </div>
  )
}
