import { useId, useState } from 'react'
import { documentApi } from '../../api/documentApi'
import type { DocumentDto, DocumentType } from '../../api/documentApi'
import { apiError } from '../../pages/pageState'

interface DocumentUploadProps {
  applicationId: string
  existingDocuments?: DocumentDto[]
  onUploadComplete?: () => void
  disabled?: boolean
}

export function DocumentUpload({ applicationId, existingDocuments = [], onUploadComplete, disabled }: DocumentUploadProps) {
  const fieldId = useId()
  const [busy, setBusy] = useState(false)
  const [deleting, setDeleting] = useState<string>()
  const [error, setError] = useState('')
  const [message, setMessage] = useState('')

  async function remove(doc: DocumentDto) {
    if (!window.confirm(`Delete “${doc.fileName}” from this draft? This cannot be undone.`)) return
    setDeleting(doc.id)
    setError('')
    setMessage('')
    try {
      await documentApi.deleteDocument(applicationId, doc.id)
      setMessage('Document deleted. If you already requested a code, request a new one.')
    } catch (reason) {
      setError(apiError(reason))
    } finally {
      setDeleting(undefined)
      onUploadComplete?.()
    }
  }

  async function download(doc: DocumentDto) {
    setError('')
    try {
      const blob = await documentApi.downloadDocument(applicationId, doc.id)
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = doc.fileName
      link.click()
      setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (reason) {
      setError(apiError(reason))
    }
  }

  return <section className="panel">
    <h2>KYC documents (at least one required)</h2>
    {error && <p role="alert" className="page-error">{error}</p>}
    {message && <p role="status" className="page-success">{message}</p>}
    {!disabled && <form className="form-grid" onSubmit={async event => {
      event.preventDefault()
      const form = event.currentTarget
      const data = new FormData(form)
      const file = data.get('file')
      setError('')
      setMessage('')
      if (!(file instanceof File) || !file.size || file.size > 10 * 1024 * 1024) {
        setError('Select a PDF, JPEG, or PNG file between 1 byte and 10 MB.')
        return
      }
      setBusy(true)
      try {
        await documentApi.uploadDocument(applicationId, data)
        form.reset()
        setMessage('Document uploaded.')
        onUploadComplete?.()
      } catch (reason) {
        setError(apiError(reason))
      } finally {
        setBusy(false)
      }
    }}>
      <label>Document type<select name="documentType" defaultValue={'GovernmentId' satisfies DocumentType}>
        <option value="GovernmentId">Government ID</option>
        <option value="AddressProof">Address proof</option>
        <option value="IncomeProof">Income proof</option>
        <option value="Other">Other supporting document</option>
      </select></label>
      <label htmlFor={fieldId}>Synthetic document (PDF, JPEG, or PNG)
        <input id={fieldId} type="file" name="file" accept=".pdf,.jpg,.jpeg,.png" required />
      </label>
      <button disabled={busy || !!deleting}>{busy ? 'Uploading…' : 'Upload document'}</button>
    </form>}
    {existingDocuments.length === 0 && <p>No documents uploaded.</p>}
    <ul className="records">{existingDocuments.map(doc => <li key={doc.id}>
      <strong>{doc.fileName}</strong>
      <p>{doc.documentTypeDisplay} · {doc.verificationStatusDisplay}</p>
      <div className="actions">
        <button disabled={deleting === doc.id} onClick={() => void download(doc)}>Download</button>
        <button className="enabled:bg-transparent! enabled:text-danger! enabled:hover:bg-danger-soft!"
          disabled={disabled || busy || !!deleting} onClick={() => void remove(doc)}>
          {deleting === doc.id ? 'Deleting…' : 'Delete'}
        </button>
      </div>
    </li>)}</ul>
  </section>
}
