import { expect, test } from '@playwright/test'
import { FakeApi, type FakeAddressMatch } from './support/fakeApi'

const MAIN: FakeAddressMatch = {
  formattedAddress: '1 Main St, Town, ST 12345',
  location: { latitude: 40.5, longitude: -75.25 },
  confidence: 'High',
}
const ELM: FakeAddressMatch = {
  formattedAddress: '9 Elm St, Town, ST 12345',
  location: { latitude: 41, longitude: -76 },
  confidence: 'High',
}

test.describe('person address', () => {
  test('an Administrator adds a person by address and the coordinates follow, read-only', async ({
    page,
  }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    api.addAddress('1 main st town', MAIN)
    await api.install(page)

    await page.goto('/personnel')
    await page.getByRole('link', { name: 'Add person' }).click()
    await expect(page.getByLabel('Latitude')).toHaveCount(0)
    await page.getByLabel('Name').fill('Addressed Person')
    await page.getByLabel('Email').fill('addressed@example.test')
    await page.getByLabel('Address').fill('1 Main St Town')
    await page.getByRole('button', { name: 'Validate address' }).click()
    await expect(page.getByRole('status')).toContainText('1 Main St, Town, ST 12345')
    await expect(page.getByRole('status')).toContainText('40.5, -75.25')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('heading', { name: 'Addressed Person' })).toBeVisible()
    await expect(page.getByText('1 Main St, Town, ST 12345', { exact: true })).toBeVisible()
    await expect(page.getByText(/40\.5, -75\.25/)).toBeVisible()
  })

  test('an Administrator edits the address from the person page', async ({ page }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    api.addAddress('1 main st town', MAIN)
    api.addAddress('9 elm st town', ELM)
    const person = api.seedPerson('Moving Person')
    await api.install(page)

    await page.goto(`/personnel/${person.id}`)
    await page.getByRole('link', { name: 'Edit', exact: true }).click()
    await page.getByLabel('Address').fill('1 Main St Town')
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.getByText(/40\.5, -75\.25/)).toBeVisible()

    await page.getByRole('link', { name: 'Edit', exact: true }).click()
    await expect(page.getByLabel('Address')).toHaveValue('1 Main St, Town, ST 12345')
    await page.getByLabel('Address').fill('9 Elm St Town')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByText('9 Elm St, Town, ST 12345', { exact: true })).toBeVisible()
    await expect(page.getByText(/41, -76/)).toBeVisible()
  })

  test('an address that cannot be located is reported and nothing is saved', async ({ page }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    api.addAddress('1 main st town', MAIN)
    const person = api.seedPerson('Steady Person')
    await api.install(page)

    await page.goto(`/personnel/${person.id}`)
    await page.getByRole('link', { name: 'Edit', exact: true }).click()
    await page.getByLabel('Address').fill('99999 Nowhere Lane')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('alert')).toContainText('could not be located')
    expect(api.people.find((p) => p.id === person.id)?.address).toBeNull()
  })

  test('an ambiguous address offers candidates and the chosen one is saved', async ({ page }) => {
    const north = { ...MAIN, formattedAddress: '128 N Main St, Springfield, IL' }
    const south = {
      ...MAIN,
      formattedAddress: '128 S Main St, Springfield, IL',
      location: { latitude: 39.79, longitude: -89.65 },
    }
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    api.addAddress('128 main st', north, south)
    const person = api.seedPerson('Choosing Person')
    await api.install(page)

    await page.goto(`/personnel/${person.id}`)
    await page.getByRole('link', { name: 'Edit', exact: true }).click()
    await page.getByLabel('Address').fill('128 Main St')
    await page.getByRole('button', { name: 'Save' }).click()

    await page.getByRole('radio', { name: '128 S Main St, Springfield, IL' }).click()
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByText('128 S Main St, Springfield, IL', { exact: true })).toBeVisible()
    await expect(page.getByText(/39\.79, -89\.65/)).toBeVisible()
  })

  test('an unavailable lookup is reported and the person is unchanged', async ({ page }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    api.addAddress('1 main st town', MAIN)
    api.geocodingDown = true
    const person = api.seedPerson('Offline Person')
    await api.install(page)

    await page.goto(`/personnel/${person.id}`)
    await page.getByRole('link', { name: 'Edit', exact: true }).click()
    await page.getByLabel('Address').fill('1 Main St Town')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('alert')).toContainText('unavailable')
    expect(api.people.find((p) => p.id === person.id)?.location).toBeNull()
  })

  test('a User cannot edit the address', async ({ page }) => {
    const api = new FakeApi(['User'])
    const person = api.seedPerson('Someone Else')
    await api.install(page)

    await page.goto(`/personnel/${person.id}`)

    await expect(page.getByRole('heading', { name: 'Someone Else' })).toBeVisible()
    await expect(page.getByRole('link', { name: 'Edit', exact: true })).toHaveCount(0)
  })
})
