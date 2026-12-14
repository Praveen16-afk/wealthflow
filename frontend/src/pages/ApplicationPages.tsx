import { useCallback, useState } from 'react'
import { isAxiosError } from 'axios'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { applicationApi } from '../api/applicationApi'
import type { AdminApplicationDetailDto, ApplicationDto, ReviewApplicationRequest } from '../api/applicationApi'
import { documentApi } from '../api/documentApi'
import { productApi } from '../api/productApi'
import { emptyOtp, OtpInput, useOtpCountdown } from '../components/common/OtpInput'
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
      {item.status === 'Rejected' && item.adminRemarks && <p>Rejection reason: {item.adminRemarks}</p>}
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
      <p className="page-note">You can save a draft now. Upload at least one document before submitting it.</p>
      <button disabled={action.busy}>Create draft</button>
    </form>}
    <Link to="/profile">Manage your profile</Link>
  </Page>
}

export function ApplicationDetail({ admin = false }: { admin?: boolean }) {
  const { id = '' } = useParams()
  const load = useCallback(async () => {
    const application = requireData<ApplicationDto | AdminApplicationDetailDto>(
      await (admin ? applicationApi.getApplicationDetail(id) : applicationApi.getApplication(id)))
    const docs = admin || application.status !== 'Draft' ? [] : requireData(await documentApi.getDocuments(id)).items
    return { application, docs }
  }, [admin, id])
  const state = usePageData(load)
  const action = useAction()
  const [rejection, setRejection] = useState<{ id: string; reason: string } | null>(null)
  const app = state.data?.application

  if (app?.id !== id) return <Page title="Application"><Feedback {...state} /></Page>

  const reviewActions: ReviewApplicationRequest['action'][] = app.status === 'Submitted' || app.status === 'DocumentsRequested'
    ? ['UnderReview']
    : app.status === 'UnderReview' ? ['Approved', 'Rejected'] : []
  const editable = app.status === 'Draft'
  const review = admin && 'canReviewDocuments' in app ? app : null
  const pending = app.documents.some(doc => doc.verificationStatus === 'Pending')
  const busy = action.busy || state.loading

  function saveReview(request: () => Promise<unknown>, success: string) {
    if (busy) return
    void action.run(async () => {
      try {
        await request()
      } catch (error) {
        if (isAxiosError(error) && error.response?.status === 409) {
          setRejection(null)
          state.reload()
        }
        throw error
      }
      setRejection(null)
      state.reload()
    }, success)
  }

  return <Page title={app.productName}>
    <p>{app.referenceNumber} · {app.statusDisplay}{(admin || editable) && ' · ₹' + app.requestedAmount.toLocaleString('en-IN')}</p>
    {!admin && !editable && <p className="page-note">This application is read-only after submission.</p>}
    {app.adminRemarks && <p>{app.status === 'Rejected' && 'Rejection reason: '}{app.adminRemarks}</p>}
    <Feedback {...state} error={action.error || state.error} message={action.message} />
    <section className="panel">
      <h2>Status history</h2>
      <ol className="records">{app.statusHistory.map(item => <li key={item.id}>
        <strong>{item.toStatusDisplay}</strong> · {new Date(item.changedAt).toLocaleString()}
        {item.remarks && <p>{item.remarks}</p>}
      </li>)}</ol>
    </section>
    {!admin && editable && <>
      {app.documents.length === 0 && <p className="page-note">
        Please upload the required documents before submitting your application.
      </p>}
      <DocumentUpload applicationId={id} existingDocuments={state.data?.docs} onUploadComplete={state.reload} />
      <ApplicationSubmission key={id} applicationId={id} reload={state.reload} ready={!state.loading && app.documents.length > 0} />
    </>}
    {(review || !editable) && <section className="panel">
      <h2>{!pending && app.documents.length > 0 ? 'Reviewed Documents' : review?.canReviewDocuments ? 'Review Documents' : 'Documents'}</h2>
      {app.documents.length === 0 && <p>No documents uploaded.</p>}
      <ul className="records">{app.documents.map(doc => <li key={doc.id}>
        <strong>{doc.fileName}</strong>
        <p>{doc.documentTypeDisplay} · {doc.verificationStatusDisplay}</p>
        {doc.verificationStatus === 'Rejected' && doc.verificationRemarks &&
          <p className="whitespace-pre-wrap">Rejection reason: {doc.verificationRemarks}</p>}
        {(doc.verifiedByUserEmail || doc.verifiedAt) && <p className="page-note">
          Reviewed{doc.verifiedByUserEmail && ' by ' + doc.verifiedByUserEmail}
          {doc.verifiedAt && ' · ' + new Date(doc.verifiedAt).toLocaleString()}
        </p>}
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
          {review?.canReviewDocuments && doc.verificationStatus === 'Pending' && rejection?.id !== doc.id && <>
            <button disabled={busy} onClick={() => saveReview(
              () => documentApi.verifyDocument(doc.id, { verificationStatus: 'Verified' }), 'Document verified.')}>Verify</button>
            <button disabled={busy} onClick={() => setRejection({ id: doc.id, reason: '' })}>Reject Document</button>
          </>}
        </div>
        {review?.canReviewDocuments && doc.verificationStatus === 'Pending' && rejection?.id === doc.id &&
          <form className="form-grid mt-3" onSubmit={event => {
            event.preventDefault()
            const remarks = rejection.reason.trim()
            if (remarks) saveReview(() => documentApi.verifyDocument(doc.id, { verificationStatus: 'Rejected', remarks }), 'Document and application rejected.')
          }}>
            <p>Rejecting this document also rejects the application. This decision is final.</p>
            <label>Reason for rejecting {doc.fileName}
              <textarea required maxLength={1000} autoFocus disabled={busy} value={rejection.reason}
                onChange={event => setRejection({ id: doc.id, reason: event.target.value })} />
            </label>
            <div className="actions">
              <button disabled={busy || !rejection.reason.trim()}>Confirm rejection</button>
              <button type="button" disabled={busy} onClick={() => setRejection(null)}>Cancel</button>
            </div>
          </form>}
      </li>)}</ul>
    </section>}
    {review && reviewActions.length > 0 && <form key={app.status} className="panel form-grid" onSubmit={event => {
      event.preventDefault()
      const values = new FormData(event.currentTarget)
      saveReview(() => applicationApi.reviewApplication(id, {
        action: String(values.get('decision')) as ReviewApplicationRequest['action'],
        remarks: String(values.get('remarks')).trim() || undefined,
      }), 'Review saved.')
    }}>
      {app.status === 'UnderReview' && review.outstandingDocuments.length > 0 && <p className="page-note">
        Approval requires at least one document and verification of every upload.
      </p>}
      <label>Decision<select name="decision" required defaultValue={reviewActions.length === 1 ? 'UnderReview' : ''} disabled={busy}>
        {reviewActions.length > 1 && <option value="" disabled>Select a decision</option>}
        {reviewActions.map(value =>
        <option key={value} value={value} disabled={value === 'Approved' && review.outstandingDocuments.length > 0}>
          {({ UnderReview: 'Start Review', Approved: 'Approve', Rejected: 'Reject' })[value]}
        </option>)}</select></label>
      <label>Remarks (required for rejection)<textarea name="remarks" maxLength={2000} /></label>
      <button disabled={busy}>Save decision</button>
    </form>}
  </Page>
}

function ApplicationSubmission({ applicationId, reload, ready }: { applicationId: string; reload: () => void; ready: boolean }) {
  const [digits, setDigits] = useState(emptyOtp)
  const [delivery, setDelivery] = useState('')
  const countdown = useOtpCountdown()
  const action = useAction()

  return <section className="panel">
    <h2>Confirm application submission</h2>
    <p>Request a code sent to your account email. Your application becomes read-only after you submit it.</p>
    <Feedback error={action.error} message={action.message || delivery} />
    <form className="form-grid" onSubmit={event => {
      event.preventDefault()
      if (!ready || action.busy || digits.some(digit => !digit)) return
      void action.run(async () => {
        await applicationApi.submitApplication(applicationId, digits.join(''))
        reload()
      }, 'Application submitted.')
    }}>
      <button type="button" disabled={!ready || action.busy || countdown.seconds > 0} onClick={() => void action.run(async () => {
        const response = await applicationApi.requestSubmissionOtp(applicationId)
        setDelivery(response.message)
        setDigits(emptyOtp())
        countdown.start()
      })}>{countdown.seconds ? `Resend in ${countdown.seconds}s` : 'Send email code'}</button>
      <OtpInput digits={digits} onChange={setDigits} disabled={!ready || action.busy} />
      <button disabled={!ready || action.busy || digits.some(digit => !digit)}>Verify and submit</button>
    </form>
  </section>
}
