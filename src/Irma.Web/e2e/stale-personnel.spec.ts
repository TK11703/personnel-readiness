import { expect, test } from '@playwright/test'
import { FakeApi } from './support/fakeApi'

test.describe('stale personnel', () => {
  test('lists people who have not updated their status, longest overdue first, and drops them after an update', async ({
    page,
  }) => {
    const api = new FakeApi(['User'], 'Una User')
    api.seedStalePerson('Newer Stale', 'Red', 4)
    api.seedStalePerson('Oldest Stale', 'Green', 8)
    api.seedPerson('Fresh Person', 'Green')
    await api.install(page)

    await page.goto('/personnel')
    await page.getByRole('link', { name: /^Not updated/ }).click()

    await expect(page).toHaveURL(/\/personnel\/stale/)
    await expect(page.getByRole('heading', { name: 'Not updated in 3 months' })).toBeVisible()
    const names = page.locator('.roster__name')
    await expect(names).toHaveText(['Oldest Stale', 'Newer Stale'])
    await expect(page.getByRole('link', { name: 'Fresh Person' })).toHaveCount(0)

    await page.getByRole('link', { name: 'Oldest Stale' }).click()
    await page.getByRole('button', { name: 'Change status' }).click()
    await page.getByLabel('Status', { exact: true }).selectOption('Yellow')
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.locator('.page-head .status-badge')).toHaveText('Yellow')

    await page.getByRole('link', { name: 'Personnel', exact: true }).click()
    await page.getByRole('link', { name: /^Not updated/ }).click()
    await expect(page.locator('.roster__name')).toHaveText(['Newer Stale'])
  })

  test('filters the stale list by status', async ({ page }) => {
    const api = new FakeApi(['User'], 'Una User')
    api.seedStalePerson('Stale Red', 'Red', 5)
    api.seedStalePerson('Stale Green', 'Green', 6)
    await api.install(page)

    await page.goto('/personnel/stale')
    await expect(page.locator('.roster__name')).toHaveText(['Stale Green', 'Stale Red'])

    await page.getByRole('button', { name: /^Red/ }).click()
    await expect(page).toHaveURL(/status=Red/)
    await expect(page.locator('.roster__name')).toHaveText(['Stale Red'])

    await page.getByRole('button', { name: /^All/ }).click()
    await expect(page.locator('.roster__name')).toHaveText(['Stale Green', 'Stale Red'])
  })
})
