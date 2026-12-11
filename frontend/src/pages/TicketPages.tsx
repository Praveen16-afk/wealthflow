import { useCallback, useEffect, useState } from 'react'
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
  const [result, setResult] = useState<{ ticketId: string; revision: string; data: AISummaryDto; message: string } | null>(null)
  const ticket = state.data
  const revision = `${ticket?.updatedAt}-${ticket?.messages.length}-${ticket?.status}`
  const { reload } = state
  useEffect(() => {
    if (!staff) return
    const timer = window.setInterval(() => { if (!document.hidden) reload() }, 30000)
    window.addEventListener('focus', reload)
    return () => { window.clearInterval(timer); window.removeEventListener('focus', reload) }
  }, [staff, reload])

  if (ticket?.id !== id || !user) return <Page title="Support ticket"><Feedback {...state} /></Page>

  const latest = result?.ticketId === id && result.revision === revision ? result : null
  const analysis = latest?.data.isLocal ? latest.data : ticket.aiSummary
  const nextStatuses = ticket.status === 'Closed' ? [] :
    (['Open', 'InProgress', 'Resolved', 'Closed'] as const).filter(value => value !== ticket.status)
  return <Page title={ticket.subject}>
    <Link to={staff ? "/support" : "/tickets"}>Back to ticket history</Link>
    <p>{ticket.categoryDisplay} · {ticket.statusDisplay}</p>
    {ticket.description && <p>{ticket.description}</p>}
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    {staff && nextStatuses.length > 0 && <section className="panel">
      <h2>Ticket status</h2>
      <form className="actions" onSubmit={event => {
        event.preventDefault()
        const status = String(new FormData(event.currentTarget).get('status')) as TicketStatus
        void action.run(async () => {
          await ticketApi.updateTicketStatus(id, { status })
          setResult(null)
          state.reload()
        }, 'Ticket status saved.')
      }}>
        <label>Status<select name="status" required key={ticket.status} defaultValue=""><option value="" disabled>Select a new status</option>
          {nextStatuses.map(value =>
            <option key={value} value={value}>{value === 'InProgress' ? 'In progress' : value}</option>)}
        </select></label>
        <button disabled={action.busy}>Update status</button>
      </form>
    </section>}
    <TicketThread ticketId={id} currentUserId={user.userId} messages={ticket.messages} onMessageAdded={() => { setResult(null); state.reload() }} />
    {staff && <section className="panel">
      <h2>Support assistant</h2>
      <p className="page-note">Use synthetic ticket content only. Review generated suggestions before sending a reply.</p>
      <button className="bg-brand hover:bg-brand-hover text-on-brand px-4 py-2 rounded-md" disabled={action.busy} onClick={() => void action.run(async () => {
        const response = await aiApi.generateSummary(id)
        setResult({ ticketId: id, revision, data: requireData(response), message: response.message === 'Success' ? '' : response.message })
        reload()
      })}>{action.busy ? 'Generating…' : 'Generate ticket analysis'}</button>
      {latest?.message && <p role="status">{latest.message}</p>}
      {(ticket.aiSummary?.isOutdated || analysis?.isOutdated) && <p role="status">The previous analysis is outdated. Generate again to include the latest conversation and verified facts.</p>}
      {analysis && <div aria-live="polite">
        <p className="page-note">
          <strong>{analysis.isLocal ? 'Rule-based demo guidance' : 'Gemini ticket analysis'}</strong>
          {' · '}{new Date(analysis.generatedAt).toLocaleString()}
          {analysis.isLocal
            ? ' · Current rule-based actions. Select Generate ticket analysis to request AI assistance.'
            : ' · Saved analysis. Check current facts before replying.'}
        </p>
        <h3>Summary</h3><p className="whitespace-pre-wrap">{analysis.summary}</p>
        <h3>Suggested reply</h3><p className="whitespace-pre-wrap">{analysis.suggestedResponse || 'No reply suggested.'}</p>
        <h3>Sentiment</h3><p>{analysis.sentimentLabel}{analysis.sentimentExplanation && ' — ' + analysis.sentimentExplanation}</p>
        <h3>Next best actions</h3>
        <p className="page-note">WealthFlow demo policies. Review each suggestion before acting. Nothing is sent or changed automatically.</p>
        <ol className="records">{analysis.nextBestActions.map(item => <li key={item.id}>
          <strong>{item.action}</strong> · {item.priority} priority
          {item.reason && <p>{item.reason}</p>}
          <p className="page-note text-sm">{item.source} · Policy {item.policy} · {item.code}</p>
        </li>)}</ol>
      </div>}
    </section>}
  </Page>
}
