import { fireEvent, renderRouter, screen, waitFor, within } from 'expo-router/testing-library'
import { activeFilterCount, emptyStudentFilters, studentFilterParams } from '../components/advisor/StudentFilters'
import { advisorHomeHandlers, page, studentListItem } from './fixtures'
import { provinces } from './infoFormFixtures'
import { mockFetch, ok, resetMobileState, session, user, type RecordedCall } from './utils'

const advisor = user({ userName: 'ayse.kaya', displayName: 'Dr. Öğr. Üyesi Ayşe Kaya', roles: ['Advisor'], studentId: null, advisorId: 1 })
const slow = { timeout: 5_000 }

async function openList() {
  resetMobileState('R0')
  const calls = mockFetch({
    ...advisorHomeHandlers,
    'POST /api/auth/refresh': () => ok(session(advisor)),
    'GET /api/reference/provinces': () => ok(provinces),
    'GET /api/students': () =>
      ok(page([
        studentListItem({ formStatus: 'Submitted', formPercent: 100, scholarshipScore: 72, needsMealScholarship: true }),
        studentListItem({ id: 2, firstName: 'Can', formStatus: 'Draft', formPercent: 70, scholarshipScore: null, needsMealScholarship: null }),
      ])),
  })
  await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler' })
  return calls
}

const lastList = (calls: RecordedCall[]) => new URLSearchParams(calls.filter((c) => c.key === 'GET /api/students').at(-1)!.search)
const choose = (group: string, option: string) => fireEvent.press(within(screen.getByLabelText(group)).getByLabelText(option))

describe('öğrencilerim filtreleri (mobil, 5.8)', () => {
  it('shows the scholarship score and form status in each row', async () => {
    await openList()

    expect(await screen.findByText('Burs puanı 72', {}, slow)).toBeTruthy()
    expect(screen.getByText('Yemek bursu')).toBeTruthy()
    expect(screen.getByText('Gönderildi')).toBeTruthy()
    expect(screen.getByText('Taslak · %70')).toBeTruthy()
  })

  it('sends form, scholarship and score filters together and clears them', async () => {
    const calls = await openList()
    await screen.findByText('Burs puanı 72', {}, slow)

    await fireEvent.press(screen.getByText('Daha fazla filtre'))
    await choose('Öğrenim durumu (OBS)', 'Erasmus')
    await choose('Kan grubu', 'AB Rh+')
    await choose('Burs', 'KYK bursu/kredisi')
    await fireEvent.changeText(screen.getByLabelText('Burs puanı en az'), '70')
    await fireEvent.press(screen.getByLabelText('Şehit/gazi yakını'))
    await fireEvent.press(screen.getByLabelText('Doğum yeri (il): seçilmedi'))
    await fireEvent.press(screen.getByLabelText('Konya'))

    await waitFor(() => {
      const q = lastList(calls)
      expect(q.get('obisStatus')).toBe('Erasmus')
      expect(q.get('bloodType')).toBe('AbPositive')
      expect(q.get('scholarship')).toBe('kyk')
      expect(q.get('scoreMin')).toBe('70')
      expect(q.get('martyrOrVeteranRelative')).toBe('true')
      expect(q.get('birthProvinceCode')).toBe('42')
    })
    expect(screen.getByText('Filtreleri gizle (6)')).toBeTruthy()

    await fireEvent.press(screen.getByText('Filtreleri temizle'))
    await waitFor(() => expect(lastList(calls).has('bloodType')).toBe(false))
  })

  it('does not send invalid numbers', () => {
    const params = studentFilterParams({ ...emptyStudentFilters, gpaMin: 'üç', scoreMin: '150', canGraduate: 'false' })

    expect(params.gpaMin).toBeUndefined()
    expect(params.scoreMin).toBeUndefined()
    expect(params.canGraduate).toBe(false)
    expect(studentFilterParams({ ...emptyStudentFilters, gpaMin: '3,5' }).gpaMin).toBe(3.5)
    expect(activeFilterCount({ ...emptyStudentFilters, martyr: true, bloodType: 'APositive' })).toBe(2)
  })
})
