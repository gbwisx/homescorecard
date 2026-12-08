export type StopType = 'house' | 'shopping center' | 'restaurant'

export type RatingValue =
  | 'very-negative'
  | 'negative'
  | 'ok'
  | 'positive'
  | 'very-positive'

export type Sentiment = 'plus' | 'minus'

export interface Criterion {
  name: string
  sentiment: Sentiment
}

export interface Stop {
  id: number
  date: string
  address: string
  type: StopType
  photoUrl: string | null
  itineraryNote: string | null
  timeToNextDestination: string | null
  distanceToNextDestination: string | null
  rating: RatingValue | null
  hasBeenRated: boolean
  criteria: Criterion[]
  notes: string | null
}

export interface CriteriaConfig {
  criteriaByType: Record<StopType, string[]>
  ratings: { value: RatingValue; label: string }[]
}

export interface StopPatch {
  rating?: RatingValue | null
  criteria?: Criterion[]
  notes?: string | null
}
