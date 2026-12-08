import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom'
import { resolveAccessKey } from './api'
import { StopDetail } from './StopDetail'
import { StopList } from './StopList'
import { StopsProvider } from './StopsContext'

function AccessDenied() {
  return (
    <div className="center-message">
      <h1>Access denied</h1>
      <p>Open this app using the full link you were given.</p>
    </div>
  )
}

export default function App() {
  if (!resolveAccessKey()) return <AccessDenied />

  return (
    <BrowserRouter>
      <StopsProvider>
        <Routes>
          <Route path="/" element={<StopList />} />
          <Route path="/stops/:id" element={<StopDetail />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </StopsProvider>
    </BrowserRouter>
  )
}
