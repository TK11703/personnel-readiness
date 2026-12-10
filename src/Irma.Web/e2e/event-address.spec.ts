import { expect, test, type Page } from '@playwright/test'
import { FakeApi, type FakeAddressMatch } from './support/fakeApi'

const MAIN: FakeAddressMatch = {
  formattedAddress: '1 Main St, Town, ST 12345',
  location: { latitude: 40.5, longitude: -75.25 },
  confidence: 'High',
}

async function openNewEvent(page: Page) {
  await page.goto('/events?month=2030-06')
  await page.getByRole('link', { name: 'New event' }).click()
}

async function fillEventDetails(page: Page, title = 'Field exercise') {
  await page.getByLabel('Title').fill(title)
  await page.getByLabel('Starts').fill('2030-06-12T09:00')
  await page.getByLabel('Ends').fill('2030-06-12T17:00')
  await page.getByLabel('Radius (miles)').fill('5')
}

test.describe('event address', () => {
  test('an Administrator creates an event by validating an address', async ({ page }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    api.addAddress('1 main st town', MAIN)
    await api.install(page)

    await openNewEvent(page)
    await fillEventDetails(page)
    await page.getByLabel('Address').fill('1 Main St Town')
    await page.getByRole('button', { name: 'Validate address' }).click()
    await expect(page.getByRole('status')).toContainText('1 Main St, Town, ST 12345')
    await expect(page.getByLabel('Latitude')).toHaveValue('40.5')
    await expect(page.getByLabel('Longitude')).toHaveValue('-75.25')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('heading', { name: 'Field exercise' })).toBeVisible()
    await expect(page.getByText(/1 Main St, Town, ST 12345/)).toBeVisible()
    expect(api.events[0].address).toBe('1 Main St, Town, ST 12345')
  })

  test('an Administrator creates an event by typing only coordinates', async ({ page }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    await api.install(page)

    await openNewEvent(page)
    await fillEventDetails(page)
    await page.getByLabel('Latitude').fill('40')
    await page.getByLabel('Longitude').fill('-75')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('heading', { name: 'Field exercise' })).toBeVisible()
    expect(api.events[0].address).toBeNull()
    expect(api.events[0].location).toEqual({ latitude: 40, longitude: -75 })
  })

  test('a User has no New event control', async ({ page }) => {
    const api = new FakeApi(['User'])
    await api.install(page)

    await page.goto('/events?month=2030-06')

    await expect(page.getByRole('link', { name: 'New event' })).toHaveCount(0)
  })

  test('an address that cannot be located is reported and the coordinates stay', async ({
    page,
  }) => {
    const api = new FakeApi(['Administrator'])
    await api.install(page)

    await openNewEvent(page)
    await page.getByLabel('Latitude').fill('12.5')
    await page.getByLabel('Longitude').fill('-70')
    await page.getByLabel('Address').fill('99999 Nowhere Lane')
    await page.getByRole('button', { name: 'Validate address' }).click()

    await expect(page.getByRole('alert')).toContainText('could not be located')
    await expect(page.getByLabel('Latitude')).toHaveValue('12.5')
    await expect(page.getByLabel('Longitude')).toHaveValue('-70')
  })

  test('an ambiguous address lists candidates and choosing one fills the coordinates', async ({
    page,
  }) => {
    const north = { ...MAIN, formattedAddress: '128 N Main St, Springfield, IL' }
    const south = {
      ...MAIN,
      formattedAddress: '128 S Main St, Springfield, IL',
      location: { latitude: 39.79, longitude: -89.65 },
    }
    const api = new FakeApi(['Administrator'])
    api.addAddress('128 main st', north, south)
    await api.install(page)

    await openNewEvent(page)
    await page.getByLabel('Address').fill('128 Main St')
    await page.getByRole('button', { name: 'Validate address' }).click()
    await expect(page.getByLabel('Latitude')).toHaveValue('')

    await page.getByRole('radio', { name: '128 S Main St, Springfield, IL' }).click()

    await expect(page.getByLabel('Latitude')).toHaveValue('39.79')
    await expect(page.getByLabel('Longitude')).toHaveValue('-89.65')
    await expect(page.getByLabel('Address')).toHaveValue('128 S Main St, Springfield, IL')
  })

  test('an unavailable lookup is reported and the event can still be saved with coordinates', async ({
    page,
  }) => {
    const api = new FakeApi(['Administrator'])
    api.addAddress('1 main st town', MAIN)
    api.geocodingDown = true
    await api.install(page)

    await openNewEvent(page)
    await fillEventDetails(page)
    await page.getByLabel('Address').fill('1 Main St Town')
    await page.getByRole('button', { name: 'Validate address' }).click()
    await expect(page.getByRole('alert')).toContainText('unavailable')

    await page.getByLabel('Latitude').fill('40')
    await page.getByLabel('Longitude').fill('-75')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('heading', { name: 'Field exercise' })).toBeVisible()
    expect(api.events[0].address).toBeNull()
  })

  test('editing the coordinates by hand removes the saved address', async ({ page }) => {
    const api = new FakeApi(['Administrator'])
    api.addAddress('1 main st town', MAIN)
    const event = api.seedEvent(
      'Field exercise',
      new Date(2030, 5, 12, 9),
      new Date(2030, 5, 12, 17),
      MAIN.location,
    )
    event.address = MAIN.formattedAddress
    await api.install(page)

    await page.goto(`/events/${event.id}`)
    await expect(page.getByText(/1 Main St, Town, ST 12345/)).toBeVisible()
    await page.getByRole('link', { name: 'Edit event' }).click()
    await expect(page.getByLabel('Address')).toHaveValue('1 Main St, Town, ST 12345')
    await page.getByLabel('Latitude').fill('41')
    await expect(page.getByLabel('Address')).toHaveValue('')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByText(/41, -75\.25/)).toBeVisible()
    await expect(page.getByText(/1 Main St, Town/)).toHaveCount(0)
    expect(api.events[0].address).toBeNull()
  })

  test('an event without an address can be edited without losing its coordinates', async ({
    page,
  }) => {
    const api = new FakeApi(['Administrator'])
    const event = api.seedEvent(
      'Field exercise',
      new Date(2030, 5, 12, 9),
      new Date(2030, 5, 12, 17),
      { latitude: 40, longitude: -75 },
    )
    await api.install(page)

    await page.goto(`/events/${event.id}`)
    await page.getByRole('link', { name: 'Edit event' }).click()
    await expect(page.getByLabel('Address')).toHaveValue('')
    await page.getByLabel('Title').fill('Renamed exercise')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('heading', { name: 'Renamed exercise' })).toBeVisible()
    expect(api.events[0].location).toEqual({ latitude: 40, longitude: -75 })
    expect(api.events[0].address).toBeNull()
  })

  test('validating an address does not save the event until Save is pressed', async ({ page }) => {
    const api = new FakeApi(['Administrator'])
    api.addAddress('1 main st town', MAIN)
    await api.install(page)

    await openNewEvent(page)
    await fillEventDetails(page)
    await page.getByLabel('Address').fill('1 Main St Town')
    await page.getByRole('button', { name: 'Validate address' }).click()
    await expect(page.getByRole('status')).toBeVisible()

    expect(api.events).toHaveLength(0)
  })
})
