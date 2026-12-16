import type { ReactNode } from 'react'
import { ThemeToggle } from '../components/common/ThemeToggle'

export function Page({ title, children, publicHeader = false }: { title: string; children: ReactNode; publicHeader?: boolean }) {
  return <section className="page">
    {publicHeader
      ? <header className="flex items-center justify-between gap-3"><h1>{title}</h1><ThemeToggle /></header>
      : <h1>{title}</h1>}
    {children}
  </section>
}

export function Feedback({ loading, error, message }: { loading?: boolean; error?: string; message?: string }) {
  return <>
    {loading && <p role="status">Loading…</p>}
    {error && <p role="alert" className="page-error">{error}</p>}
    {message && <p role="status" className="page-success">{message}</p>}
  </>
}
