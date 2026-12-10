import { expect, test, type Page } from '@playwright/test'
import { FakeApi } from './support/fakeApi'

// 0.05 degrees of latitude is about 3.45 miles; 0.2 degrees is about 13.8 miles.
const HERE = { latitude: 40, longitude: -75 }
const NEAR = { latitude: 40.05, longitude: -75 }
const FAR = { latitude: 40.2, longitude: -75 }

function seedPeople(api: FakeApi) {
  api.seedPerson('Near Green', 'Green', undefined, NEAR)
  api.seedPerson('Near Red', 'Red', undefined, HERE)
  api.seedPerson('Far Yellow', 'Yellow', undefined, FAR)
  api.seedPerson('Nowhere Person', 'Green')
}

async function createEvent(page: Page, radius: string) {
  await page.getByRole('link', { name: 'New event' }).click()
  await page.getByLabel('Title').fill('Field exercise')
  await page.getByLabel('Starts').fill('2030-06-12T09:00')
  await page.getByLabel('Ends').fill('2030-06-12T17:00')
  await page.getByLabel('Latitude').fill('40')
  await page.getByLabel('Longitude').fill('-75')
  await page.getByLabel('Radius (miles)').fill(radius)
  await page.getByRole('button', { name: 'Save' }).click()
}

test.describe('events', () => {
  test('an Administrator creates an event and sees linked people and their statuses', async ({
    page,
  }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    seedPeople(api)
    await api.install(page)

    await page.goto('/events?month=2030-06')
    await createEvent(page, '5')

    const table = page.getByRole('table', { name: 'Linked personnel' })
    await expect(
      page.getByRole('img', { name: /Map of the event range: 2 personnel/ }),
    ).toBeVisible()
    await expect(table.getByRole('row', { name: /Near Red/ })).toHaveClass(/row--Red/)
    await expect(table.getByRole('row', { name: /Near Green/ })).toContainText('Green')
    await expect(table.getByText('Far Yellow')).toHaveCount(0)
    await expect(
      page.getByRole('region', { name: 'Location unknown' }).getByText('Nowhere Person'),
    ).toBeVisible()
  })

  test('editing the radius recalculates the linked people', async ({ page }) => {
    const api = new FakeApi(['Administrator'])
    seedPeople(api)
    const event = api.seedEvent(
      'Field exercise',
      new Date(2030, 5, 12, 9),
      new Date(2030, 5, 12, 17),
    )
    await api.install(page)

    await page.goto(`/events/${event.id}`)
    await expect(page.getByText('Far Yellow')).toHaveCount(0)

    await page.getByRole('link', { name: 'Edit event' }).click()
    await page.getByLabel('Radius (miles)').fill('20')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('row', { name: /Far Yellow/ })).toBeVisible()
  })

  test('cancelling an event updates the detail page and the calendar', async ({ page }) => {
    const api = new FakeApi(['Administrator'])
    const event = api.seedEvent(
      'Field exercise',
      new Date(2030, 5, 12, 9),
      new Date(2030, 5, 12, 17),
    )
    await api.install(page)

    await page.goto(`/events/${event.id}`)
    await page.getByRole('button', { name: 'Cancel event' }).click()
    await page.getByRole('button', { name: 'Confirm cancel' }).click()
    await expect(page.getByText('This event is cancelled.')).toBeVisible()
    await expect(page.getByRole('button', { name: 'Cancel event' })).toHaveCount(0)

    await page.goto('/events?month=2030-06')
    await expect(page.getByRole('link', { name: /Field exercise \(cancelled\)/ })).toBeVisible()
  })

  test('a User sees events but cannot create, edit or cancel them', async ({ page }) => {
    const api = new FakeApi(['User'])
    seedPeople(api)
    const event = api.seedEvent(
      'Field exercise',
      new Date(2030, 5, 12, 9),
      new Date(2030, 5, 12, 17),
    )
    await api.install(page)

    await page.goto('/events?month=2030-06')
    await expect(page.getByRole('link', { name: 'Field exercise' })).toBeVisible()
    await expect(page.getByRole('link', { name: 'New event' })).toHaveCount(0)

    await page.goto(`/events/${event.id}`)
    await expect(page.getByRole('heading', { name: 'Field exercise' })).toBeVisible()
    await expect(page.getByRole('link', { name: 'Edit event' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Cancel event' })).toHaveCount(0)
  })
})
