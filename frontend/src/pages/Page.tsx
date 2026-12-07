import type { ReactNode } from 'react'

export function Page({ title, children }: { title: string; children: ReactNode }) {
  return <section className="page"><h1>{title}</h1>{children}</section>
}

export function Feedback({ loading, error, message }: { loading?: boolean; error?: string; message?: string }) {
  return <>
    {loading && <p role="status">Loading…</p>}
    {error && <p role="alert" className="page-error">{error}</p>}
    {message && <p role="status" className="page-success">{message}</p>}
  </>
}
