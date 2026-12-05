import type { TicketSummary } from '../types/ticket'

interface SummaryPanelProps {
  summary: TicketSummary | null
  loading: boolean
}

interface BarItem {
  label: string
  count: number
  tone: 'open' | 'in_progress' | 'closed' | 'low' | 'medium' | 'high'
}

function BreakdownChart({
  heading,
  items,
  total,
}: {
  heading: string
  items: BarItem[]
  total: number
}) {
  return (
    <div className="summary-group">
      <h3>{heading}</h3>
      <ul className="bar-list">
        {items.map((item) => {
          const pct = total > 0 ? Math.round((item.count / total) * 100) : 0
          return (
            <li key={item.label} className="bar-row">
              <div className="bar-meta">
                <span>{item.label}</span>
                <span className="bar-count">
                  {item.count} <small>({pct}%)</small>
                </span>
              </div>
              <div
                className="bar-track"
                role="progressbar"
                aria-label={`${item.label}: ${item.count}`}
                aria-valuenow={item.count}
                aria-valuemin={0}
                aria-valuemax={Math.max(total, 1)}
              >
                <div
                  className={`bar-fill tone-${item.tone}`}
                  style={{ width: `${pct}%` }}
                />
              </div>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

export function SummaryPanel({ summary, loading }: SummaryPanelProps) {
  if (loading && !summary) {
    return (
      <section className="card summary-card" aria-label="Ticket summary">
        <h2>Ticket Summary</h2>
        <p className="muted">Loading summary from database...</p>
      </section>
    )
  }

  if (!summary) {
    return null
  }

  const statusItems: BarItem[] = [
    { label: 'Open', count: summary.by_status.open, tone: 'open' },
    {
      label: 'In Progress',
      count: summary.by_status.in_progress,
      tone: 'in_progress',
    },
    { label: 'Closed', count: summary.by_status.closed, tone: 'closed' },
  ]

  const priorityItems: BarItem[] = [
    { label: 'High', count: summary.by_priority.high, tone: 'high' },
    { label: 'Medium', count: summary.by_priority.medium, tone: 'medium' },
    { label: 'Low', count: summary.by_priority.low, tone: 'low' },
  ]

  return (
    <section className="card summary-card" aria-label="Ticket summary">
      <div className="card-header">
        <h2>Ticket Summary</h2>
        <span className="total-badge">{summary.total} total</span>
      </div>

      <div className="kpi-grid">
        <div className="kpi-tile">
          <span className="kpi-value">{summary.by_status.open}</span>
          <span className="kpi-label">Open</span>
        </div>
        <div className="kpi-tile">
          <span className="kpi-value">{summary.by_status.in_progress}</span>
          <span className="kpi-label">In Progress</span>
        </div>
        <div className="kpi-tile">
          <span className="kpi-value">{summary.by_status.closed}</span>
          <span className="kpi-label">Closed</span>
        </div>
      </div>

      <div className="summary-charts">
        <BreakdownChart
          heading="By Status"
          items={statusItems}
          total={summary.total}
        />
        <BreakdownChart
          heading="By Priority"
          items={priorityItems}
          total={summary.total}
        />
      </div>
    </section>
  )
}
