import { renderRouter, screen, within } from 'expo-router/testing-library'
import { advisorHomeHandlers, studentDetailHandlers } from './fixtures'
import { sampleScore } from './scoringFixtures'
import { mockFetch, ok, resetMobileState, session, user, type MockResult } from './utils'

type Handlers = Record<string, (request: { body: unknown }) => MockResult>

const advisor = user({ userName: 'ayse.kaya', displayName: 'Dr. Öğr. Üyesi Ayşe Kaya', roles: ['Advisor'], studentId: null, advisorId: 1 })
const slow = { timeout: 5_000 }

async function openDetail(handlers: Handlers = {}) {
  resetMobileState('R0')
  mockFetch({ ...advisorHomeHandlers, ...studentDetailHandlers(), 'POST /api/auth/refresh': () => ok(session(advisor)), ...handlers })
  await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })
}

describe('burs puanı (danışman, mobil)', () => {
  it('shows total, need badge, priority group, warnings and the category breakdown', async () => {
    await openDetail({ 'GET /api/students/1/scholarship-score': () => ok(sampleScore) })

    const view = await screen.findByTestId('scholarship-score', {}, slow)
    expect(within(view).getByLabelText('Toplam puan 87 / 100')).toBeTruthy()
    expect(within(view).getByText('Yemek bursu ihtiyacı var')).toBeTruthy()
    expect(within(view).getByText('Öncelikli: Şehit/gazi yakını')).toBeTruthy()
    expect(within(view).getByText('Disiplin cezası var (OBİS)')).toBeTruthy()
    expect(within(view).getByText('A. Kişi başı gelir')).toBeTruthy()
    expect(within(view).getByText('30 / 40')).toBeTruthy()
    expect(within(view).getByText("kişi başı 6.500 TL, net asgari ücretin %29,5'i")).toBeTruthy()
    expect(within(view).getByText('+20')).toBeTruthy()
  })

  it('explains when the student has not filled the form', async () => {
    await openDetail()

    expect(await screen.findByText('Öğrenci bilgi formunu henüz doldurmadı; puan hesaplanamıyor.', {}, slow)).toBeTruthy()
  })
})
