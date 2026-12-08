import { useState } from 'react'
import type { StopType } from './types'

const ICONS: Record<StopType, string> = {
  house: '🏠',
  'shopping center': '🛍️',
  restaurant: '🍽️',
}

export const TYPE_LABELS: Record<StopType, string> = {
  house: 'House',
  'shopping center': 'Shopping Center',
  restaurant: 'Restaurant',
}

export function Photo({
  url,
  type,
  className,
}: {
  url: string | null
  type: StopType
  className: string
}) {
  const [failed, setFailed] = useState(false)
  if (!url || failed) {
    return (
      <div className={`${className} photo-placeholder`} aria-hidden="true">
        {ICONS[type]}
      </div>
    )
  }
  return (
    <img
      className={className}
      src={url}
      alt=""
      loading="lazy"
      referrerPolicy="no-referrer"
      onError={() => setFailed(true)}
    />
  )
}
