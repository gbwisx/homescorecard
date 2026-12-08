import { useEffect, useState } from 'react'
import { Navigate, useNavigate, useParams } from 'react-router-dom'
import { api } from './api'
import { Photo, TYPE_LABELS } from './Photo'
import { useStops } from './StopsContext'
import type { Criterion, RatingValue, Sentiment, Stop } from './types'
import { useAutosave } from './useAutosave'

export function StopDetail() {
  const { id } = useParams()
  const { stops } = useStops()
  const stopId = Number(id)
  const known = Number.isInteger(stopId) ? stops[stopId] : undefined
  if (!known) return <Navigate to="/" replace />
  return <StopDetailLoaded key={stopId} stopId={stopId} />
}

function StopDetailLoaded({ stopId }: { stopId: number }) {
  const { stops, config, replaceStop } = useStops()
  const navigate = useNavigate()
  const { status, queue, flush } = useAutosave(stopId, replaceStop)

  // Always start from fresh server data so edits from the others show up.
  const [stop, setStop] = useState<Stop | null>(null)
  const [rating, setRating] = useState<RatingValue | null>(null)
  const [criteria, setCriteria] = useState<Criterion[]>([])
  const [notes, setNotes] = useState('')
  const [openCriterion, setOpenCriterion] = useState<string | null>(null)
  const [moving, setMoving] = useState(false)
  const [navError, setNavError] = useState(false)

  useEffect(() => {
    let cancelled = false
    api
      .getStop(stopId)
      .then((fresh) => {
        if (cancelled) return
        replaceStop(fresh)
        setStop(fresh)
        setRating(fresh.rating)
        setCriteria(fresh.criteria)
        setNotes(fresh.notes ?? '')
      })
      .catch(() => {
        if (!cancelled) setStop(stops[stopId])
      })
    return () => {
      cancelled = true
    }
    // Load once per stop.
  }, [stopId])

  if (!stop) return <div className="center-message">Loading…</div>

  const isRestaurant = stop.type === 'restaurant'
  const available = config.criteriaByType[stop.type]

  function chooseRating(value: RatingValue) {
    const next = rating === value ? null : value
    setRating(next)
    queue({ rating: next }, 'now')
  }

  function setSentiment(name: string, sentiment: Sentiment | null) {
    const next = criteria.filter((c) => c.name !== name)
    if (sentiment) next.push({ name, sentiment })
    // Keep the configured order so the saved list is stable.
    next.sort((a, b) => available.indexOf(a.name) - available.indexOf(b.name))
    setCriteria(next)
    setOpenCriterion(null)
    queue({ criteria: next }, 'now')
  }

  async function goNext() {
    setMoving(true)
    setNavError(false)
    try {
      if (!(await flush())) throw new Error('unsaved')
      let list = stops
      if (isRestaurant) {
        const done = await api.completeStop(stopId)
        replaceStop(done)
        list = stops.map((s) => (s.id === stopId ? done : s))
      }
      for (let k = 1; k < list.length; k++) {
        const candidate = list[(stopId + k) % list.length]
        if (!candidate.hasBeenRated) {
          navigate(`/stops/${candidate.id}`)
          return
        }
      }
      navigate('/')
    } catch {
      setNavError(true)
      setMoving(false)
    }
  }

  async function close() {
    await flush()
    navigate('/')
  }

  const mapsUrl = `https://maps.apple.com/?q=${encodeURIComponent(`${stop.address}, Minnesota`)}`

  return (
    <div className="page detail">
      <header className="top-bar">
        <button className="btn-link" onClick={close}>
          ← List
        </button>
        <span className={`save-status ${status}`}>
          {status === 'saving' && 'Saving…'}
          {status === 'idle' && !isRestaurant && 'Saved'}
          {status === 'error' && "Couldn't save, retrying…"}
        </span>
      </header>

      <Photo url={stop.photoUrl} type={stop.type} className="hero" />

      <section className="info">
        <h1>
          <a href={mapsUrl}>{stop.address}</a>
        </h1>
        <div className="stop-meta">
          <span className="type-label">{TYPE_LABELS[stop.type]}</span>
          <span>{stop.date}</span>
        </div>
        {stop.itineraryNote && <p className="note">{stop.itineraryNote}</p>}
        {(stop.timeToNextDestination || stop.distanceToNextDestination) && (
          <p className="next-leg">
            Next stop: {[stop.timeToNextDestination, stop.distanceToNextDestination].filter(Boolean).join(' · ')}
          </p>
        )}
      </section>

      {isRestaurant ? (
        <section className="break-time">
          <div className="break-title">Break Time</div>
          <p>We're stopping to eat.</p>
        </section>
      ) : (
        <>
          <section>
            <h2>Rating</h2>
            <div className="rating-buttons">
              {config.ratings.map((r) => (
                <button
                  key={r.value}
                  className={`btn rating-btn rating-${r.value}${rating === r.value ? ' selected' : ''}`}
                  aria-pressed={rating === r.value}
                  onClick={() => chooseRating(r.value)}
                >
                  {r.label}
                </button>
              ))}
            </div>
          </section>

          <section>
            <h2>What stood out?</h2>
            <div className="criteria-grid">
              {available.flatMap((name) => {
                const chosen = criteria.find((c) => c.name === name)
                const open = openCriterion === name
                const button = (
                  <button
                    key={name}
                    className={`btn criterion${chosen ? ` chosen-${chosen.sentiment}` : ''}${open ? ' open' : ''}`}
                    aria-expanded={open}
                    onClick={() => setOpenCriterion(open ? null : name)}
                  >
                    {name}
                    {chosen && <strong>{chosen.sentiment === 'plus' ? ' +' : ' −'}</strong>}
                  </button>
                )
                if (!open) return [button]
                return [
                  button,
                  <div key={`${name}-picker`} className="sentiment-picker">
                    <button className="btn plus" onClick={() => setSentiment(name, 'plus')}>
                      + Plus
                    </button>
                    <button className="btn minus" onClick={() => setSentiment(name, 'minus')}>
                      − Minus
                    </button>
                    {chosen && (
                      <button className="btn clear" onClick={() => setSentiment(name, null)}>
                        Clear
                      </button>
                    )}
                  </div>,
                ]
              })}
            </div>
          </section>

          <section>
            <h2>Notes</h2>
            <textarea
              value={notes}
              rows={5}
              maxLength={5000}
              placeholder="Anything to remember about this place…"
              onChange={(e) => {
                setNotes(e.target.value)
                queue({ notes: e.target.value }, 'debounced')
              }}
              onBlur={() => void flush()}
            />
          </section>
        </>
      )}

      <footer className="action-bar">
        {navError && <div className="nav-error">Couldn't save. Check your connection and try again.</div>}
        <div className="actions">
          <button className="btn close-btn" onClick={close}>
            Close
          </button>
          <button className="btn next-btn" onClick={goNext} disabled={moving}>
            Next →
          </button>
        </div>
      </footer>
    </div>
  )
}
