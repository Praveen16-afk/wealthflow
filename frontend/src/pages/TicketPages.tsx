import { useCallback, useEffect, useState } from 'react'
import { isAxiosError } from 'axios'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { aiApi } from '../api/aiApi'
import { ticketApi } from '../api/ticketApi'
import type { AISummaryDto, TicketCategory, TicketStatus } from '../api/ticketApi'
import { TicketThread } from '../components/domain/TicketThread'
import { useAuth } from '../hooks/useAuth'
import { Feedback, Page } from './Page'
import { requireData, useAction, usePageData } from './pageState'

const categories: Record<TicketCategory, string> = {
  AccountIssues: 'Account issues', KYCIssues: 'KYC documents', ApplicationIssues: 'Applications',
  PaymentIssues: 'Payment issues', InvestmentQueries: 'Investment queries', GeneralSupport: 'General support',
}

export function TicketList({ staff = false }: { staff?: boolean }) {
  const navigate = useNavigate()
  const [query, setQuery] = useSearchParams()
  const page = Math.max(1, Math.trunc(Number(query.get('page')) || 1))
  const statuses: TicketStatus[] = ['Open', 'InProgress', 'Resolved', 'Closed']
  const status = statuses.find(value => value === query.get('status'))
  const load = useCallback(async () => requireData(await ticketApi.getTickets({ pageNumber: page, status })), [page, status])
  const setPage = (next: number) => setQuery(previous => {
    const updated = new URLSearchParams(previous)
    updated.set('page', String(next))
    return updated
  })
  const state = usePageData(load)
  const action = useAction()
  return <Page title={staff ? 'Support queue' : 'My support tickets'}>
    <Feedback {...state} error={action.error || state.error} />
    {!staff && <form className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const values = new FormData(event.currentTarget)
      void action.run(async () => {
        const ticket = requireData(await ticketApi.createTicket({
          subject: String(values.get('subject')).trim(),
          description: String(values.get('description')).trim(),
          category: String(values.get('category')) as TicketCategory,
        }))
        navigate('/tickets/' + ticket.id)
      })
    }}>
      <h2>Open a ticket</h2>
      <label>Subject<input name="subject" required maxLength={200} /></label>
      <label>Category<select name="category">{Object.entries(categories).map(([value, label]) =>
        <option key={value} value={value}>{label}</option>)}</select></label>
      <label>Description<textarea name="description" /></label>
      <button disabled={action.busy}>Create ticket</button>
    </form>}
    <label>Ticket history
      <select value={status ?? ''} onChange={event => setQuery(event.target.value ? { status: event.target.value } : {})}>
        <option value="">All statuses</option>
        {statuses.map(value => <option key={value} value={value}>{value === 'InProgress' ? 'In progress' : value}</option>)}
      </select>
    </label>
    {state.data?.items.length === 0 && <p>No tickets found.</p>}
    <ul className="records">{state.data?.items.map(ticket => <li key={ticket.id}>
      <Link to={(staff ? '/support/tickets/' : '/tickets/') + ticket.id}>{ticket.subject}</Link>
      <p>{ticket.categoryDisplay} · {ticket.statusDisplay} · {new Date(ticket.createdAt).toLocaleDateString()}</p>
    </li>)}</ul>
    <div className="actions">
      {state.data?.hasPreviousPage && <button disabled={state.loading} onClick={() => setPage(page - 1)}>Previous</button>}
      {state.data?.hasNextPage && <button disabled={state.loading} onClick={() => setPage(page + 1)}>Next</button>}
    </div>
  </Page>
}

export function TicketDetail({ staff = false }: { staff?: boolean }) {
  const { id = '' } = useParams()
  const { user } = useAuth()
  const load = useCallback(async () => requireData(await ticketApi.getTicket(id)), [id])
  const state = usePageData(load)
  const action = useAction()
  const generation = useAction()
  const busy = action.busy || generation.busy
  const [result, setResult] = useState<{ ticketId: string; revision: string; data: AISummaryDto; message: string } | null>(null)
  const ticket = state.data
  const closed = ticket?.status === 'Closed'
  const summary = ticket?.aiSummary
  // Without saved analysis, each GET returns a fresh, unsaved local preview.
  const preview = summary?.isLocal && !summary.isOutdated
  const savedAt = summary?.isLocal ? null : summary?.generatedAt
  const revision = `${ticket?.updatedAt}-${ticket?.messages.length}-${ticket?.status}-${savedAt}-${summary?.isOutdated}`
  const { reload } = state
  useEffect(() => {
    if (closed) return
    const timer = window.setInterval(() => { if (!document.hidden) reload() }, 30000)
    window.addEventListener('focus', reload)
    return () => { window.clearInterval(timer); window.removeEventListener('focus', reload) }
  }, [closed, reload])

  if (ticket?.id !== id || !user) return <Page title="Support ticket"><Feedback {...state} /></Page>

  const latest = !closed && result?.ticketId === id && result.revision === revision ? result : null
  const analysis = latest?.data ?? (preview ? null : summary)
  const outdated = analysis?.isOutdated || (analysis?.isLocal && summary?.isOutdated)
  const fallback = latest?.data.isLocal && !latest.data.isOutdated
  const buttonLabel = fallback || generation.error ? 'Retry ticket analysis' : 'Generate ticket analysis'
  const nextStatuses = (['Open', 'InProgress', 'Resolved', 'Closed'] as const).filter(value => value !== ticket.status)

  async function refreshAfter<T>(request: Promise<T>) {
    try {
      const response = await request
      reload()
      return response
    } catch (error) {
      if (isAxiosError(error) && error.response?.status === 409) reload()
      throw error
    }
  }
  return <Page title={ticket.subject}>
    <Link to={staff ? "/support" : "/tickets"}>Back to ticket history</Link>
    <p>{ticket.categoryDisplay} · {ticket.statusDisplay}</p>
    {ticket.description && <p>{ticket.description}</p>}
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    {closed && <section className="panel" role="status">
      <p>This ticket is closed and read-only. You can still review the conversation below.</p>
      {!staff && <Link to="/tickets">Raise New Ticket</Link>}
    </section>}
    {staff && !closed && <section className="panel">
      <h2>Ticket status</h2>
      <form className="actions" onSubmit={event => {
        event.preventDefault()
        const status = String(new FormData(event.currentTarget).get('status')) as TicketStatus
        void action.run(async () => {
          await refreshAfter(ticketApi.updateTicketStatus(id, { status }))
          setResult(null)
        }, 'Ticket status saved.')
      }}>
        <label>Status<select name="status" required key={ticket.status} defaultValue=""><option value="" disabled>Select a new status</option>
          {nextStatuses.map(value =>
            <option key={value} value={value}>{value === 'InProgress' ? 'In progress' : value}</option>)}
        </select></label>
        <button disabled={busy}>Update status</button>
      </form>
    </section>}
    <TicketThread key={id} ticketId={id} currentUserId={user.userId} messages={ticket.messages}
      readOnly={closed} onRefresh={() => { setResult(null); reload() }} />
    {staff && <section className="panel">
      <h2>Support assistant</h2>
      {closed && !analysis && <p className="page-note">No analysis was saved before this ticket was closed.</p>}
      {!closed && <>
        {!analysis && !generation.busy && !generation.error && <>
          <h3>No analysis generated yet.</h3>
          <p className="page-note">Analyze the conversation to see a summary, a draft reply, customer sentiment and suggested next steps. Use synthetic tickets only.</p>
        </>}
        {outdated && <p role="status">The previous analysis is outdated. Generate again to include the latest conversation and verified facts.</p>}
        {latest?.message && <p role="status">{latest.message}</p>}
        <Feedback error={generation.error} />
        <button className="mt-3 bg-brand hover:bg-brand-hover text-on-brand px-4 py-2 rounded-md" disabled={busy} onClick={() => void generation.run(async () => {
          const response = await refreshAfter(aiApi.generateSummary(id))
          setResult({ ticketId: id, revision, data: requireData(response), message: response.message === 'Success' ? '' : response.message })
        })}>{generation.busy ? 'Generating…' : buttonLabel}</button>
      </>}
      {analysis && <div aria-live="polite">
        {analysis.isLocal ? <p className="page-note mt-3"><strong>Rule-based demo guidance</strong></p> : <>
          <p className="page-note mt-3">
            <strong>Gemini ticket analysis</strong>
            {' · '}<time dateTime={analysis.generatedAt}>{new Date(analysis.generatedAt).toLocaleString()}</time>
            {closed ? ' · Saved analysis from before closure.' : ' · Saved analysis. Check current facts before replying.'}
          </p>
          <h3>Summary</h3><p className="whitespace-pre-wrap">{analysis.summary}</p>
          <h3>Suggested reply</h3><p className="whitespace-pre-wrap">{analysis.suggestedResponse || 'No reply suggested.'}</p>
          <h3>Sentiment</h3><p>{analysis.sentimentLabel}{analysis.sentimentExplanation && ' — ' + analysis.sentimentExplanation}</p>
        </>}
        <h3>Next best actions</h3>
        {!closed && <p className="page-note">WealthFlow demo policies. Review each suggestion before acting. Nothing is sent or changed automatically.</p>}
        <ol className="records">{analysis.nextBestActions.map(item => <li key={item.id}>
          <strong>{item.action}</strong> · {item.priority} priority
          {item.reason && <p>{item.reason}</p>}
          <p className="page-note text-sm">{[item.source, item.policy && 'Policy ' + item.policy, item.code].filter(Boolean).join(' · ')}</p>
        </li>)}</ol>
      </div>}
    </section>}
  </Page>
}
