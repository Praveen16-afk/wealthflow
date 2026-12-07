import { useCallback, useEffect, useState } from 'react'
import { isAxiosError } from 'axios'

export function apiError(error: unknown): string {
  if (isAxiosError(error)) {
    const body = error.response?.data
    const details = Array.isArray(body?.errors) ? body.errors.join(' ') : ''
    return details || body?.message || body?.title || error.message
  }
  return error instanceof Error ? error.message : 'The request failed.'
}

export function requireData<T>(response: { data: T | null; message: string }): T {
  if (response.data === null) throw new Error(response.message || 'The server returned no data.')
  return response.data
}

export function usePageData<T>(load: () => Promise<T>) {
  const [revision, setRevision] = useState(0)
  const [data, setData] = useState<T | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const reload = useCallback(() => setRevision(value => value + 1), [])

  useEffect(() => {
    let active = true
    setLoading(true)
    setError('')
    load().then(value => {
      if (active) setData(value)
    }).catch(reason => {
      if (active) setError(apiError(reason))
    }).finally(() => {
      if (active) setLoading(false)
    })
    return () => { active = false }
  }, [load, revision])

  return { data, loading, error, reload }
}

export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [message, setMessage] = useState('')
  async function run(action: () => Promise<unknown>, success = '') {
    setBusy(true)
    setError('')
    setMessage('')
    try {
      await action()
      setMessage(success)
    } catch (reason) {
      setError(apiError(reason))
    } finally {
      setBusy(false)
    }
  }
  return { busy, error, message, run }
}
