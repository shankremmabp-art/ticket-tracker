import { useState, type FormEvent } from 'react'
import { suggestTicket } from '../api/ticketsApi'
import type {
  CreateTicketInput,
  SuggestTicketResponse,
  TicketPriority,
  TicketStatus,
} from '../types/ticket'

interface CreateTicketFormProps {
  canEdit: boolean
  onCreate: (input: CreateTicketInput) => Promise<void>
}

const TITLE_MAX_LENGTH = 120
const DESCRIPTION_MAX_LENGTH = 4000

export function CreateTicketForm({ canEdit, onCreate }: CreateTicketFormProps) {
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [priority, setPriority] = useState<TicketPriority>('medium')
  const [status, setStatus] = useState<TicketStatus>('open')
  const [titleError, setTitleError] = useState<string | null>(null)
  const [descriptionError, setDescriptionError] = useState<string | null>(null)
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [suggesting, setSuggesting] = useState(false)
  const [suggestion, setSuggestion] = useState<SuggestTicketResponse | null>(
    null,
  )

  function validate(): boolean {
    let valid = true
    const trimmedTitle = title.trim()

    if (!trimmedTitle) {
      setTitleError('Title is required.')
      valid = false
    } else if (trimmedTitle.length > TITLE_MAX_LENGTH) {
      setTitleError(`Title must be ${TITLE_MAX_LENGTH} characters or fewer.`)
      valid = false
    } else {
      setTitleError(null)
    }

    if (description.trim().length > DESCRIPTION_MAX_LENGTH) {
      setDescriptionError(
        `Description must be ${DESCRIPTION_MAX_LENGTH} characters or fewer.`,
      )
      valid = false
    } else {
      setDescriptionError(null)
    }

    return valid
  }

  async function handleSuggest() {
    setSubmitError(null)
    if (!validate()) {
      return
    }

    setSuggesting(true)
    try {
      const result = await suggestTicket({
        title: title.trim(),
        description: description.trim() ? description.trim() : null,
      })
      setPriority(result.priority)
      setSuggestion(result)
    } catch (error) {
      setSubmitError(
        error instanceof Error
          ? error.message
          : 'Failed to generate AI suggestion.',
      )
    } finally {
      setSuggesting(false)
    }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setSubmitError(null)

    if (!validate()) {
      return
    }

    setSubmitting(true)
    try {
      await onCreate({
        title: title.trim(),
        description: description.trim() ? description.trim() : null,
        status,
        priority,
      })

      setTitle('')
      setDescription('')
      setPriority('medium')
      setStatus('open')
      setTitleError(null)
      setDescriptionError(null)
      setSuggestion(null)
    } catch (error) {
      setSubmitError(
        error instanceof Error ? error.message : 'Failed to create ticket.',
      )
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <section className="card" aria-label="Create ticket">
      <h2>New Ticket</h2>
      {!canEdit && (
        <p className="lock-notice">
          Sign in to create new support tickets.
        </p>
      )}
      <form className="ticket-form" onSubmit={handleSubmit} noValidate>
        <div className="field">
          <div className="field-label-row">
            <label htmlFor="ticket-title">
              Title <span className="required">*</span>
            </label>
            <span className="char-count">
              {title.length}/{TITLE_MAX_LENGTH}
            </span>
          </div>
          <input
            id="ticket-title"
            type="text"
            value={title}
            maxLength={TITLE_MAX_LENGTH + 20}
            placeholder="e.g., Checkout page returns 500 error"
            aria-invalid={titleError !== null}
            onChange={(e) => {
              setTitle(e.target.value)
              if (titleError) {
                setTitleError(null)
              }
            }}
            disabled={submitting || suggesting}
          />
          {titleError && (
            <p className="field-error" role="alert">
              {titleError}
            </p>
          )}
        </div>

        <div className="field">
          <label htmlFor="ticket-description">Description</label>
          <textarea
            id="ticket-description"
            rows={3}
            value={description}
            placeholder="Steps to reproduce or customer impact (optional)"
            aria-invalid={descriptionError !== null}
            onChange={(e) => {
              setDescription(e.target.value)
              if (descriptionError) {
                setDescriptionError(null)
              }
            }}
            disabled={submitting || suggesting}
          />
          {descriptionError && (
            <p className="field-error" role="alert">
              {descriptionError}
            </p>
          )}
        </div>

        <div className="form-row">
          <div className="field">
            <label htmlFor="ticket-priority">Priority</label>
            <select
              id="ticket-priority"
              value={priority}
              onChange={(e) => setPriority(e.target.value as TicketPriority)}
              disabled={submitting || suggesting}
            >
              <option value="low">Low</option>
              <option value="medium">Medium</option>
              <option value="high">High</option>
            </select>
          </div>

          <div className="field">
            <label htmlFor="ticket-status">Status</label>
            <select
              id="ticket-status"
              value={status}
              onChange={(e) => setStatus(e.target.value as TicketStatus)}
              disabled={submitting || suggesting}
            >
              <option value="open">Open</option>
              <option value="in_progress">In Progress</option>
              <option value="closed">Closed</option>
            </select>
          </div>
        </div>

        {suggestion && (
          <div className="ai-suggest-box" role="status">
            <div className="ai-suggest-header">
              <strong>AI Suggestion</strong>
              <span className="ai-source-badge">
                {suggestion.source === 'llm' ? 'Live LLM' : 'Smart Fallback'}
              </span>
            </div>
            <p className="ai-summary-text">{suggestion.summary}</p>
            <div className="ai-suggest-actions">
              <button
                type="button"
                className="btn-ghost btn-compact"
                onClick={() => setDescription(suggestion.summary)}
              >
                Use as Description
              </button>
              <button
                type="button"
                className="btn-ghost btn-compact"
                onClick={() => setSuggestion(null)}
              >
                Dismiss
              </button>
            </div>
          </div>
        )}

        {submitError && (
          <div className="error-banner" role="alert">
            {submitError}
          </div>
        )}

        <div className="form-actions">
          <button
            type="button"
            className="btn-ghost"
            disabled={!canEdit || submitting || suggesting}
            onClick={() => void handleSuggest()}
          >
            {suggesting ? 'Suggesting...' : 'Suggest Priority & Summary'}
          </button>

          <button
            type="submit"
            className="btn-primary"
            disabled={!canEdit || submitting || suggesting}
          >
            {submitting ? 'Creating...' : 'Create Ticket'}
          </button>
        </div>
      </form>
    </section>
  )
}
