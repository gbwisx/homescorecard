import type { CriteriaConfig, Stop, StopPatch } from './types'

const KEY_STORAGE = 'homescorecard.accessKey'

// The key arrives as ?key=<guid>; remember it so navigation, refresh and a
// Home Screen bookmark keep working.
export function resolveAccessKey(): string | null {
  const fromUrl = new URLSearchParams(window.location.search).get('key')
  if (fromUrl) {
    localStorage.setItem(KEY_STORAGE, fromUrl)
    return fromUrl
  }
  return localStorage.getItem(KEY_STORAGE)
}

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const key = localStorage.getItem(KEY_STORAGE) ?? ''
  const res = await fetch(path, {
    ...init,
    headers: {
      'X-Access-Key': key,
      ...(init.body ? { 'Content-Type': 'application/json' } : {}),
    },
  })
  if (res.status === 401) {
    localStorage.removeItem(KEY_STORAGE)
    window.location.reload()
    throw new ApiError(401, 'Access denied')
  }
  if (!res.ok) throw new ApiError(res.status, `Request failed (${res.status})`)
  return (await res.json()) as T
}

export const api = {
  getStops: () => request<Stop[]>('/api/stops'),
  getStop: (id: number) => request<Stop>(`/api/stops/${id}`),
  getCriteria: () => request<CriteriaConfig>('/api/criteria'),
  patchStop: (id: number, patch: StopPatch) =>
    request<Stop>(`/api/stops/${id}`, { method: 'PATCH', body: JSON.stringify(patch) }),
  completeStop: (id: number) =>
    request<Stop>(`/api/stops/${id}/complete`, { method: 'POST' }),
}
