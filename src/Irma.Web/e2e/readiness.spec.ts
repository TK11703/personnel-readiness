import { expect, test } from '@playwright/test'
import { FakeApi } from './support/fakeApi'

test.describe('personnel readiness', () => {
  test('a User changes another person status and it persists after reload', async ({ page }) => {
    const api = new FakeApi(['User'], 'Una User')
    api.seedPerson('Grace Hopper', 'Green')
    await api.install(page)

    await page.goto('/personnel')
    await expect(page.getByRole('link', { name: 'Grace Hopper' })).toBeVisible()

    await page
      .getByRole('group', { name: 'Change status for Grace Hopper' })
      .getByRole('button', { name: 'Set Grace Hopper to Red' })
      .click()
    await expect(page.getByLabel('Status', { exact: true })).toHaveValue('Red')
    await page.getByLabel('Note').fill('missing paperwork')
    await page.getByRole('button', { name: 'Save' }).click()

    const row = page.getByRole('row', { name: /Grace Hopper/ })
    await expect(row.getByText('Red', { exact: true })).toBeVisible()

    await page.reload()
    await expect(
      page.getByRole('row', { name: /Grace Hopper/ }).getByText('Red', { exact: true }),
    ).toBeVisible()

    await page.getByRole('link', { name: 'Grace Hopper' }).click()
    const history = page.getByRole('table', { name: 'Status history' })
    await expect(history).toContainText('Una User')
    await expect(history).toContainText('Green → Red')
    await expect(history).toContainText('missing paperwork')
  })

  test('an Administrator adds a person who shows as Green', async ({ page }) => {
    const api = new FakeApi(['Administrator'], 'Ada Admin')
    await api.install(page)

    await page.goto('/personnel')
    await page.getByRole('link', { name: 'Add person' }).click()
    await expect(page.getByLabel('Initial status')).toHaveValue('Green')
    await page.getByLabel('Name').fill('New Person')
    await page.getByLabel('Email').fill('new.person@example.test')
    await page.getByRole('button', { name: 'Save' }).click()

    await expect(page.getByRole('heading', { name: 'New Person' })).toBeVisible()
    await expect(page.locator('.page-head .status-badge')).toHaveText('Green')
  })

  test('a User sees no add, edit or remove controls', async ({ page }) => {
    const api = new FakeApi(['User'])
    api.seedPerson('Someone Else')
    await api.install(page)

    await page.goto('/personnel')
    await expect(page.getByRole('link', { name: 'Someone Else' })).toBeVisible()

    await expect(page.getByRole('link', { name: 'Add person' })).toHaveCount(0)
    await expect(page.getByRole('link', { name: /^Edit / })).toHaveCount(0)
    await expect(page.getByRole('group', { name: /Change status for/ })).toHaveCount(1)
  })
})
