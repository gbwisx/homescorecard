import { useEffect, useRef } from 'react'
import { Link } from 'react-router-dom'
import { Photo, TYPE_LABELS } from './Photo'
import { useStops } from './StopsContext'
import type { Stop } from './types'

function StatusLabel({ stop }: { stop: Stop }) {
  const { config } = useStops()
  if (stop.type === 'restaurant') {
    return stop.hasBeenRated ? <span className="pill pill-break">Break</span> : null
  }
  if (!stop.rating) return null
  const label = config.ratings.find((r) => r.value === stop.rating)?.label ?? stop.rating
  return <span className={`pill rating-${stop.rating}`}>{label}</span>
}

export function StopList() {
  const { stops } = useStops()
  const firstUnrated = useRef<HTMLAnchorElement | null>(null)

  const firstUnratedId = stops.find((s) => !s.hasBeenRated)?.id
  const doneCount = stops.filter((s) => s.hasBeenRated).length
  const allDone = doneCount === stops.length

  useEffect(() => {
    firstUnrated.current?.scrollIntoView({ block: 'start' })
  }, [])

  const rows: React.ReactNode[] = []
  let lastDate = ''
  for (const stop of stops) {
    if (stop.date !== lastDate) {
      lastDate = stop.date
      rows.push(
        <h2 className="day-header" key={`day-${stop.date}`}>
          {stop.date}
        </h2>,
      )
    }
    rows.push(
      <Link
        key={stop.id}
        to={`/stops/${stop.id}`}
        ref={stop.id === firstUnratedId ? firstUnrated : undefined}
        className={`stop-row${stop.hasBeenRated ? ' done' : ''}`}
      >
        <Photo url={stop.photoUrl} type={stop.type} className="thumb" />
        <div className="stop-main">
          <div className="stop-address">{stop.address}</div>
          <div className="stop-meta">
            <span className="type-label">{TYPE_LABELS[stop.type]}</span>
            <StatusLabel stop={stop} />
          </div>
        </div>
        <div className="check" aria-label={stop.hasBeenRated ? 'Done' : undefined}>
          {stop.hasBeenRated ? '✓' : ''}
        </div>
      </Link>,
    )
  }

  return (
    <div className="page">
      <header className="top-bar">
        <h1>Home Scorecard</h1>
        <span className="progress">
          {doneCount} / {stops.length} done
        </span>
      </header>
      {allDone && <div className="banner">All stops done 🎉</div>}
      <main>{rows}</main>
    </div>
  )
}
