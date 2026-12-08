import { createContext, useCallback, useContext, useEffect, useState } from 'react'
import type { ReactNode } from 'react'
import { api } from './api'
import type { CriteriaConfig, Stop } from './types'

interface StopsState {
  stops: Stop[]
  config: CriteriaConfig
  replaceStop: (stop: Stop) => void
  reload: () => Promise<void>
}

const StopsContext = createContext<StopsState | null>(null)

export function useStops(): StopsState {
  const ctx = useContext(StopsContext)
  if (!ctx) throw new Error('useStops must be used inside StopsProvider')
  return ctx
}

export function StopsProvider({ children }: { children: ReactNode }) {
  const [stops, setStops] = useState<Stop[] | null>(null)
  const [config, setConfig] = useState<CriteriaConfig | null>(null)
  const [error, setError] = useState(false)

  const reload = useCallback(async () => {
    setStops(await api.getStops())
  }, [])

  useEffect(() => {
    Promise.all([api.getStops(), api.getCriteria()])
      .then(([s, c]) => {
        setStops(s)
        setConfig(c)
      })
      .catch(() => setError(true))
  }, [])

  const replaceStop = useCallback((stop: Stop) => {
    setStops((prev) => prev && prev.map((s) => (s.id === stop.id ? stop : s)))
  }, [])

  if (error) {
    return (
      <div className="center-message">
        <p>Couldn't load the itinerary.</p>
        <button className="btn" onClick={() => window.location.reload()}>
          Retry
        </button>
      </div>
    )
  }
  if (!stops || !config) return <div className="center-message">Loading…</div>

  return (
    <StopsContext.Provider value={{ stops, config, replaceStop, reload }}>
      {children}
    </StopsContext.Provider>
  )
}
