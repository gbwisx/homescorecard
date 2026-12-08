import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from './api'
import type { Stop, StopPatch } from './types'

export type SaveStatus = 'idle' | 'saving' | 'error'

const NOTES_DEBOUNCE_MS = 800
const RETRY_MS = 3000

// Queues partial updates for one stop and sends them in order. Failed saves are
// kept and retried; nothing is dropped.
export function useAutosave(id: number, onSaved: (stop: Stop) => void) {
  const pending = useRef<StopPatch>({})
  const running = useRef<Promise<boolean> | null>(null)
  const debounce = useRef<number | undefined>(undefined)
  const retry = useRef<number | undefined>(undefined)
  const onSavedRef = useRef(onSaved)
  const flushRef = useRef<() => Promise<boolean>>(async () => true)
  const [status, setStatus] = useState<SaveStatus>('idle')

  useEffect(() => {
    onSavedRef.current = onSaved
  })

  // Resolves true when everything queued so far has been saved.
  const flush = useCallback((): Promise<boolean> => {
    window.clearTimeout(debounce.current)
    if (running.current) return running.current
    const run = async (): Promise<boolean> => {
      while (Object.keys(pending.current).length > 0) {
        const patch = pending.current
        pending.current = {}
        setStatus('saving')
        try {
          onSavedRef.current(await api.patchStop(id, patch))
        } catch {
          pending.current = { ...patch, ...pending.current }
          setStatus('error')
          retry.current = window.setTimeout(() => void flushRef.current(), RETRY_MS)
          return false
        }
      }
      setStatus('idle')
      return true
    }
    running.current = run().finally(() => {
      running.current = null
    })
    return running.current
  }, [id])

  useEffect(() => {
    flushRef.current = flush
  }, [flush])

  const queue = useCallback(
    (patch: StopPatch, mode: 'now' | 'debounced') => {
      pending.current = { ...pending.current, ...patch }
      window.clearTimeout(debounce.current)
      window.clearTimeout(retry.current)
      if (mode === 'now') void flush()
      else debounce.current = window.setTimeout(() => void flush(), NOTES_DEBOUNCE_MS)
    },
    [flush],
  )

  return { status, queue, flush }
}
