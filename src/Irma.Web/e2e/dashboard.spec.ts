import { expect, test } from '@playwright/test'
import { FakeApi } from './support/fakeApi'

test.describe('dashboard', () => {
  test('counts update after a status change and drill-down lists the right people', async ({
    page,
  }) => {
    const api = new FakeApi(['User'], 'Una User')
    api.seedPerson('Red Person', 'Red')
    api.seedPerson('Yellow Person', 'Yellow')
    api.seedPerson('Green One', 'Green')
    api.seedPerson('Green Two', 'Green')
    await api.install(page)

    await page.goto('/')
    await expect(page.locator('.tally--Red')).toContainText('1')
    await expect(page.locator('.tally--Green')).toContainText('2')
    await expect(page.getByText('4 personnel')).toBeVisible()
    await expect(page.getByText('2 of 4 Green')).toBeVisible()

    // Change a Green person to Red, then come back to the dashboard.
    await page.getByRole('link', { name: 'Personnel', exact: true }).click()
    await page
      .getByRole('group', { name: 'Change status for Green One' })
      .getByRole('button', { name: 'Set Green One to Red' })
      .click()
    await expect(page.getByLabel('Status', { exact: true })).toHaveValue('Red')
    await page.getByLabel('Status', { exact: true }).selectOption('Red')
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(
      page.getByRole('row', { name: /Green One/ }).getByText('Red', { exact: true }),
    ).toBeVisible()
    await page.getByRole('link', { name: 'Dashboard' }).click()

    await expect(page.locator('.tally--Red')).toContainText('2')
    await expect(page.locator('.tally--Green')).toContainText('1')
    await expect(page.getByRole('region', { name: 'Recent status changes' })).toContainText(
      'Green → Red',
    )

    // Drill down from the Red count.
    await page.locator('.tally--Red').click()
    await expect(page).toHaveURL(/\/personnel\?status=Red/)
    await expect(page.getByRole('link', { name: 'Red Person' })).toBeVisible()
    await expect(page.getByRole('link', { name: 'Green One' })).toBeVisible()
    await expect(page.getByRole('link', { name: 'Yellow Person' })).toHaveCount(0)
  })

  test('Needs attention lists people who have not updated their status, not Red people', async ({
    page,
  }) => {
    const api = new FakeApi(['User'], 'Una User')
    api.seedPerson('Recent Red', 'Red')
    api.seedStalePerson('Stale Green', 'Green', 5)
    await api.install(page)

    await page.goto('/')

    const attention = page.getByRole('region', { name: 'Needs attention' })
    await expect(attention.getByRole('link', { name: 'Stale Green' })).toBeVisible()
    await expect(attention.getByRole('link', { name: 'Recent Red' })).toHaveCount(0)

    await attention.getByRole('link', { name: 'Stale Green' }).click()
    await page.getByRole('button', { name: 'Change status' }).click()
    await page.getByLabel('Status', { exact: true }).selectOption('Yellow')
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.locator('.page-head .status-badge')).toHaveText('Yellow')

    await page.getByRole('link', { name: 'Dashboard' }).click()
    await expect(page.getByRole('region', { name: 'Needs attention' })).toHaveCount(0)
  })

  test('shows a getting started message when there is no data', async ({ page }) => {
    const api = new FakeApi(['User'])
    await api.install(page)

    await page.goto('/')

    await expect(page.getByText(/An administrator can add personnel/)).toBeVisible()
  })
})
