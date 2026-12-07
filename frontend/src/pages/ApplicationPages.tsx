import { useCallback, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { applicationApi } from '../api/applicationApi'
import type { ReviewApplicationRequest } from '../api/applicationApi'
import { documentApi } from '../api/documentApi'
import { productApi } from '../api/productApi'
import { DocumentUpload } from '../components/domain/DocumentUpload'
import { Feedback, Page } from './Page'
import { requireData, useAction, usePageData } from './pageState'

export function ApplicationList({ admin = false }: { admin?: boolean }) {
  const [page, setPage] = useState(1)
  const load = useCallback(async () => requireData(await (admin
    ? applicationApi.getAllApplications({ pageNumber: page })
    : applicationApi.getApplications({ pageNumber: page }))), [admin, page])
  const state = usePageData(load)
  return <Page title={admin ? 'Application review' : 'My applications'}>
    {!admin && <Link to="/products">Start an application</Link>}
    <Feedback {...state} />
    {state.data?.items.length === 0 && <p>No applications found.</p>}
    <ul className="records">{state.data?.items.map(item => <li key={item.id}>
      <Link to={(admin ? '/admin/applications/' : '/applications/') + item.id}>{item.productName} · {item.referenceNumber}</Link>
      <p>{item.statusDisplay}</p>
    </li>)}</ul>
    <div className="actions">
      {state.data?.hasPreviousPage && <button disabled={state.loading} onClick={() => setPage(page - 1)}>Previous</button>}
      {state.data?.hasNextPage && <button disabled={state.loading} onClick={() => setPage(page + 1)}>Next</button>}
    </div>
  </Page>
}

export function NewApplication() {
  const [query] = useSearchParams()
  const productId = query.get('product') ?? ''
  const navigate = useNavigate()
  const load = useCallback(async () => productId ? requireData(await productApi.getProduct(productId)) : null, [productId])
  const state = usePageData(load)
  const action = useAction()
  const product = state.data

  return <Page title={product ? 'Apply for ' + product.name : 'New application'}>
    <Feedback {...state} error={action.error || state.error} />
    {!productId && <Link to="/products">Choose a banking product</Link>}
    {product?.description && <p>{product.description}</p>}
    {product?.eligibilityRequirements && <p>{product.eligibilityRequirements}</p>}
    {product?.isActive && <form className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const fields = new FormData(event.currentTarget)
      void action.run(async () => {
        const draft = requireData(await applicationApi.createApplication({
          productId,
          requestedAmount: Number(fields.get('amount')),
          purpose: String(fields.get('purpose')).trim() || undefined,
          employmentStatus: String(fields.get('employment')).trim() || undefined,
          annualIncome: fields.get('income') ? Number(fields.get('income')) : undefined,
        }))
        navigate('/applications/' + draft.id)
      })
    }}>
      <label>Requested amount (INR)<input name="amount" type="number" required step="0.01"
        min={Math.max(0.01, product.minAmount ?? 0)} max={product.maxAmount ?? undefined} /></label>
      <label>Purpose<input name="purpose" maxLength={500} /></label>
      <label>Employment status<input name="employment" maxLength={50} /></label>
      <label>Annual income (INR)<input name="income" type="number" min={0} step="0.01" /></label>
      <button disabled={action.busy}>Create draft</button>
    </form>}
    <Link to="/profile">Manage your profile</Link>
  </Page>
}

export function ApplicationDetail({ admin = false }: { admin?: boolean }) {
  const { id = '' } = useParams()
  const load = useCallback(async () => {
    const application = requireData(await (admin ? applicationApi.getApplicationDetail(id) : applicationApi.getApplication(id)))
    const docs = admin || application.status !== 'Draft' ? [] : requireData(await documentApi.getDocuments(id)).items
    return { application, docs }
  }, [admin, id])
  const state = usePageData(load)
  const action = useAction()
  const [documentRemarks, setDocumentRemarks] = useState('')
  const app = state.data?.application

  if (app?.id !== id) return <Page title="Application"><Feedback {...state} /></Page>

  const reviewActions: ReviewApplicationRequest['action'][] = app.status === 'Submitted' || app.status === 'DocumentsRequested'
    ? ['UnderReview']
    : app.status === 'UnderReview' ? ['DocumentsRequested', 'Approved', 'Rejected'] : []
  const editable = app.status === 'Draft'


  return <Page title={app.productName}>
    <p>{app.referenceNumber} · {app.statusDisplay}{(admin || editable) && ' · ₹' + app.requestedAmount.toLocaleString('en-IN')}</p>
    {!admin && !editable && <p className="page-note">This application is read-only after submission.</p>}
    {app.adminRemarks && <p>{app.adminRemarks}</p>}
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    <section className="panel">
      <h2>Status history</h2>
      <ol className="records">{app.statusHistory.map(item => <li key={item.id}>
        <strong>{item.toStatusDisplay}</strong> · {new Date(item.changedAt).toLocaleString()}
        {item.remarks && <p>{item.remarks}</p>}
      </li>)}</ol>
    </section>
    {!admin && editable && <>
      <DocumentUpload applicationId={id} existingDocuments={state.data?.docs} onUploadComplete={state.reload} />
      <button disabled={action.busy || state.loading} onClick={() => void action.run(async () => {
        await applicationApi.submitApplication(id)
        state.reload()
      }, 'Application submitted.')}>Submit application</button>
    </>}
    {admin && <section className="panel">
      <h2>Review documents</h2>
      <label>Reason for document rejection<input value={documentRemarks} onChange={event => setDocumentRemarks(event.target.value)} /></label>
      {app.documents.length === 0 && <p>No documents uploaded.</p>}
      <ul className="records">{app.documents.map(doc => <li key={doc.id}>
        <strong>{doc.fileName}</strong><p>{doc.verificationStatusDisplay}</p>
        <div className="actions">
          <button disabled={action.busy} onClick={() => void action.run(async () => {
            const blob = await documentApi.downloadDocument(id, doc.id)
            const url = URL.createObjectURL(blob)
            const link = document.createElement('a')
            link.href = url
            link.download = doc.fileName
            link.click()
            setTimeout(() => URL.revokeObjectURL(url), 1000)
          })}>Download</button>
          {(['Verified', 'Rejected'] as const).map(status => <button key={status} disabled={action.busy || doc.verificationStatus === status || (status === 'Rejected' && !documentRemarks.trim())}
            onClick={() => void action.run(async () => {
              await documentApi.verifyDocument(doc.id, { verificationStatus: status, remarks: documentRemarks.trim() || undefined })
              state.reload()
            }, 'Document review saved.')}>{status === 'Verified' ? 'Verify' : 'Reject document'}</button>)}
        </div>
      </li>)}</ul>
    </section>}
    {admin && reviewActions.length > 0 && <form className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const values = new FormData(event.currentTarget)
      void action.run(async () => {
        await applicationApi.reviewApplication(id, {
          action: String(values.get('decision')) as ReviewApplicationRequest['action'],
          remarks: String(values.get('remarks')).trim() || undefined,
        })
        state.reload()
      }, 'Review saved.')
    }}>
      <label>Decision<select name="decision">{reviewActions.map(value =>
        <option key={value} value={value}>{({ UnderReview: 'Start review', DocumentsRequested: 'Request documents', Approved: 'Approve', Rejected: 'Reject' })[value]}</option>)}</select></label>
      <label>Remarks<textarea name="remarks" /></label>
      <button disabled={action.busy || state.loading}>Save decision</button>
    </form>}
  </Page>
}
