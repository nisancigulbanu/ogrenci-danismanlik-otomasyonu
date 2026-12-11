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

describe('özel filtre (mobil, 8.3)', () => {
  const dialog = () => screen.getByLabelText('Filtre alanları')
  /** "+ Koşul ekle" katalog yüklenince açılır; düğmeye o zaman basılır. */
  const pressAdd = async () => {
    await waitFor(() => expect(screen.getByRole('button', { name: '+ Koşul ekle' })).toBeEnabled(), slow)
    await fireEvent.press(screen.getByRole('button', { name: '+ Koşul ekle' }))
    await screen.findByLabelText('Filtre alanları')
  }
  async function openAdd() {
    const calls = await openList()
    await screen.findByText('Burs puanı 72', {}, slow)
    await fireEvent.press(screen.getByText('Daha fazla filtre'))
    await pressAdd()
    return calls
  }
  const pickField = async (search: string, label: string) => {
    await fireEvent.changeText(screen.getByLabelText('Alan ara'), search)
    await fireEvent.press(within(dialog()).getByLabelText(label))
  }

  it('adds a condition, sends it, keeps its chip when the panel is hidden and removes it', async () => {
    const calls = await openAdd()

    await pickField('gano', 'GANO (OBS)')
    expect(screen.getByText("OBS'den gelen salt okunur bilgi")).toBeTruthy()
    await choose('İşlem', '>')
    await fireEvent.changeText(screen.getByLabelText('Değer'), '3,30')
    await fireEvent.press(screen.getByText('Ekle'))

    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['gpa:gt:3.30']))
    expect(screen.getByLabelText('Koşulu düzenle: GANO > 3,30')).toBeTruthy()
    expect(screen.getByText('Filtreleri gizle (1)')).toBeTruthy()

    await fireEvent.press(screen.getByText('Filtreleri gizle (1)'))
    expect(screen.queryByText('+ Koşul ekle')).toBeNull()
    await fireEvent.press(screen.getByLabelText('Koşulu kaldır: GANO > 3,30'))
    await waitFor(() => expect(lastList(calls).has('c')).toBe(false))
    expect(screen.queryByTestId('custom-filter')).toBeNull()
  })

  it('picks several options from a searchable list', async () => {
    const calls = await openAdd()

    await pickField('doğum', 'Doğum yeri (il)')
    await fireEvent.changeText(screen.getByLabelText('Seçenek ara'), 'kon')
    expect(screen.queryByLabelText('Ankara')).toBeNull()
    await fireEvent.press(screen.getByLabelText('Konya'))
    await fireEvent.changeText(screen.getByLabelText('Seçenek ara'), '')
    await fireEvent.press(screen.getByLabelText('Ankara'))
    expect(screen.getByText('2 seçili')).toBeTruthy()
    await fireEvent.press(screen.getByText('Ekle'))

    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['birthProvince:in:42,6']))
    expect(screen.getByLabelText('Koşulu düzenle: Doğum yeri (il): Konya, Ankara')).toBeTruthy()
  })

  it('shows the error and sends nothing for an invalid range', async () => {
    const calls = await openAdd()

    await pickField('yaş', 'Yaş')
    await choose('İşlem', 'arasında')
    await fireEvent.changeText(screen.getByLabelText('En az (yaş)'), '30')
    await fireEvent.changeText(screen.getByLabelText('En çok (yaş)'), '20')
    await fireEvent.press(screen.getByText('Ekle'))

    expect(screen.getByText('Alt sınır üst sınırdan büyük olamaz.')).toBeTruthy()
    expect(calls.filter((c) => c.key === 'GET /api/students').every((c) => !new URLSearchParams(c.search).has('c'))).toBe(true)
  })

  it('edits a condition from its chip and clears all filters', async () => {
    const calls = await openAdd()
    await pickField('gano', 'GANO (OBS)')
    await choose('İşlem', '≥')
    await fireEvent.changeText(screen.getByLabelText('Değer'), '3,3')
    await fireEvent.press(screen.getByText('Ekle'))
    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['gpa:gte:3.3']))

    await fireEvent.press(screen.getByLabelText('Koşulu düzenle: GANO ≥ 3,30'))
    expect(await screen.findByText('Koşulu düzenle')).toBeTruthy()
    expect(screen.getByLabelText('Değer')).toHaveProp('value', '3,3')
    await fireEvent.changeText(screen.getByLabelText('Değer'), '3,5')
    await fireEvent.press(screen.getByText('Kaydet'))
    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['gpa:gte:3.5']))

    await fireEvent.press(screen.getByText('Filtreleri temizle'))
    await waitFor(() => expect(lastList(calls).has('c')).toBe(false))
  })

  it('builds yes/no and date conditions', async () => {
    const calls = await openAdd()
    await pickField('araba', 'Araba')
    await choose('Değer', 'Hayır')
    await fireEvent.press(screen.getByText('Ekle'))
    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['ownsCar:eq:false']))

    await pressAdd()
    await pickField('kayıt', 'Kayıt tarihi (OBS)')
    await choose('İşlem', '<')
    await fireEvent.changeText(screen.getByLabelText('Tarih'), '01.09.2024')
    await fireEvent.press(screen.getByText('Ekle'))

    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['ownsCar:eq:false', 'enrolledOn:lt:2024-09-01']))
    expect(screen.getByLabelText('Koşulu düzenle: Kayıt tarihi < 1 Eyl 2024')).toBeTruthy()
  })
})
