import { Route, Routes } from 'react-router-dom'
import { Layout } from './components/Layout'
import { PageNotFound } from './components/Empty'
import { DashboardPage } from './pages/DashboardPage'
import { EventDetailPage } from './pages/EventDetailPage'
import { EventEditPage, EventNewPage } from './pages/EventFormPage'
import { EventsPage } from './pages/EventsPage'
import { PersonDetailPage } from './pages/PersonDetailPage'
import { PersonEditPage, PersonNewPage } from './pages/PersonFormPage'
import { PersonnelPage } from './pages/PersonnelPage'
import { StalePersonnelPage } from './pages/StalePersonnelPage'

export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<DashboardPage />} />
        <Route path="personnel" element={<PersonnelPage />} />
        <Route path="personnel/new" element={<PersonNewPage />} />
        <Route path="personnel/stale" element={<StalePersonnelPage />} />
        <Route path="personnel/:id" element={<PersonDetailPage />} />
        <Route path="personnel/:id/edit" element={<PersonEditPage />} />
        <Route path="events" element={<EventsPage />} />
        <Route path="events/new" element={<EventNewPage />} />
        <Route path="events/:id" element={<EventDetailPage />} />
        <Route path="events/:id/edit" element={<EventEditPage />} />
        <Route path="*" element={<PageNotFound />} />
      </Route>
    </Routes>
  )
}
