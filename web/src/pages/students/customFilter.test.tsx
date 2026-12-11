import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { StudentPage } from '../../api/types'
import { buildCondition, conditionLabel, draftFromCondition, emptyDraft, parseCondition, type ConditionDraft } from '../../lib/customFilter'
import { filterCatalog } from '../../test/filterCatalogFixture'
import { mockFetch, renderApp, session } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const emptyPage: StudentPage = { items: [], totalCount: 0, page: 1, pageSize: 20 }
const onePage: StudentPage = {
  items: [
    {
      id: 1,
      studentNumber: '220201034',
      firstName: 'Mehmet',
      lastName: 'Yılmaz',
      classYear: 3,
      status: 'Active',
      isActive: true,
      canGraduate: false,
      gpa: 3.4,
      totalEcts: 128,
      advisorName: null,
      lastMeetingDate: null,
      requiresAttention: false,
      gpaAtRisk: false,
      graduationEcts: 240,
      formStatus: 'Submitted',
      formPercent: 100,
      scholarshipScore: 72,
      needsMealScholarship: false,
    },
  ],
  totalCount: 1,
  page: 1,
  pageSize: 20,
}

const draft = (changes: Partial<ConditionDraft>): ConditionDraft => ({ field: '', op: '', value: '', value2: '', choices: [], ...changes })
const lastList = (calls: { key: string; query: URLSearchParams }[]) => calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query

beforeEach(() => {
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte'), revokeObjectURL: vi.fn() }))
})

describe('özel filtre: koşul metni (8.3)', () => {
  it('labels conditions in Turkish with formatted values', () => {
    expect(conditionLabel('gpa:gt:3.3', filterCatalog)).toBe('GANO > 3,30')
    expect(conditionLabel('age:between:20..25', filterCatalog)).toBe('Yaş: 20 – 25 arası')
    expect(conditionLabel('age:gte:25', filterCatalog)).toBe('Yaş ≥ 25')
    expect(conditionLabel('birthProvince:in:42,6', filterCatalog)).toBe('Doğum yeri (il): Konya, Ankara')
    expect(conditionLabel('birthProvince:nin:42', filterCatalog)).toBe('Doğum yeri (il): Konya dışında')
    expect(conditionLabel('housing:empty', filterCatalog)).toBe('Kaldığı yer: cevaplanmamış')
    expect(conditionLabel('ownsCar:eq:false', filterCatalog)).toBe('Araba: Hayır')
    expect(conditionLabel('disabilityPercentage:gte:40', filterCatalog)).toBe('Engel oranı ≥ %40')
    expect(conditionLabel('householdIncome:lte:20000', filterCatalog)).toBe('Aile aylık geliri ≤ 20.000 ₺')
    expect(conditionLabel('enrolledOn:lt:2024-09-01', filterCatalog)).toBe('Kayıt tarihi < 1 Eyl 2024')
  })

  it('shows unknown conditions as they are', () => {
    expect(parseCondition('foo:eq:1', filterCatalog)).toBeNull()
    expect(parseCondition('gpa:in:3', filterCatalog)).toBeNull()
    expect(conditionLabel('foo:eq:1', filterCatalog)).toBe('foo:eq:1')
    expect(conditionLabel('gpa:gt:3', undefined)).toBe('gpa:gt:3')
  })

  it('builds conditions from Turkish input', () => {
    expect(buildCondition(draft({ field: 'gpa', op: 'gt', value: '3,30' }), filterCatalog)).toEqual({ raw: 'gpa:gt:3.30' })
    expect(buildCondition(draft({ field: 'householdIncome', op: 'lte', value: '20.000' }), filterCatalog)).toEqual({ raw: 'householdIncome:lte:20000' })
    expect(buildCondition(draft({ field: 'householdIncome', op: 'lte', value: '20.000,50' }), filterCatalog)).toEqual({ raw: 'householdIncome:lte:20000.50' })
    expect(buildCondition(draft({ field: 'age', op: 'between', value: '20', value2: '25' }), filterCatalog)).toEqual({ raw: 'age:between:20..25' })
    expect(buildCondition(draft({ field: 'birthProvince', op: 'in', choices: ['42', '6'] }), filterCatalog)).toEqual({ raw: 'birthProvince:in:42,6' })
    expect(buildCondition(draft({ field: 'housing', op: 'empty' }), filterCatalog)).toEqual({ raw: 'housing:empty' })
    expect(buildCondition(draft({ field: 'ownsCar', op: 'eq', value: 'true' }), filterCatalog)).toEqual({ raw: 'ownsCar:eq:true' })
    expect(buildCondition(draft({ field: 'enrolledOn', op: 'gte', value: '2024-09-01' }), filterCatalog)).toEqual({ raw: 'enrolledOn:gte:2024-09-01' })
  })

  it('explains invalid input', () => {
    const error = (changes: Partial<ConditionDraft>) => buildCondition(draft(changes), filterCatalog).error
    expect(error({})).toBe('Bir alan seçin.')
    expect(error({ field: 'gpa', op: 'gt', value: '' })).toBe('GANO için bir değer girin.')
    expect(error({ field: 'gpa', op: 'gt', value: '5' })).toBe('GANO 0 ile 4 arasında olmalıdır.')
    expect(error({ field: 'gpa', op: 'gt', value: '3,333' })).toBe('GANO en fazla 2 ondalık basamaklı bir sayı olmalıdır.')
    expect(error({ field: 'age', op: 'gt', value: '25,5' })).toBe('Yaş tam sayı olmalıdır.')
    expect(error({ field: 'age', op: 'between', value: '30', value2: '20' })).toBe('Alt sınır üst sınırdan büyük olamaz.')
    expect(error({ field: 'birthProvince', op: 'in' })).toBe('En az bir seçenek seçin.')
    expect(error({ field: 'enrolledOn', op: 'gt', value: '' })).toBe('Kayıt tarihi için bir tarih seçin.')
  })

  it('turns a condition back into input for editing', () => {
    expect(draftFromCondition(parseCondition('gpa:between:2.5..3.3', filterCatalog)!)).toEqual(draft({ field: 'gpa', op: 'between', value: '2,5', value2: '3,3' }))
    expect(draftFromCondition(parseCondition('birthProvince:nin:42,6', filterCatalog)!)).toEqual(draft({ field: 'birthProvince', op: 'nin', choices: ['42', '6'] }))
    expect(emptyDraft(filterCatalog.fields.find((f) => f.key === 'ownsCar'))).toEqual(draft({ field: 'ownsCar', op: 'eq', value: 'true' }))
  })
})

describe('özel filtre: öğrenci listesi (8.3)', () => {
  it('adds a condition from the dialog, sends it to the API, keeps it in the address bar and removes it', async () => {
    const calls = mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: onePage }) })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Koşul ekle' }))
    const dialog = await screen.findByRole('dialog', { name: 'Koşul ekle' })
    await u.selectOptions(within(dialog).getByLabelText('Alan'), 'GANO (OBS)')
    expect(within(dialog).getByText("OBS'den gelen salt okunur bilgi")).toBeInTheDocument()
    await u.selectOptions(within(dialog).getByLabelText('İşlem'), 'gt')
    await u.type(within(dialog).getByLabelText('Değer'), '3,30')
    await u.click(within(dialog).getByRole('button', { name: 'Ekle' }))

    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['gpa:gt:3.30']))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    const chips = screen.getByRole('list', { name: 'Özel filtre koşulları' })
    expect(within(chips).getByText('GANO > 3,30')).toBeInTheDocument()

    await u.click(within(chips).getByRole('button', { name: 'Koşulu kaldır: GANO > 3,30' }))
    await waitFor(() => expect(lastList(calls).has('c')).toBe(false))
    expect(screen.queryByRole('list', { name: 'Özel filtre koşulları' })).not.toBeInTheDocument()
  })

  it('finds a field by search and picks several options from a long list', async () => {
    const calls = mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: onePage }) })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Koşul ekle' }))
    const dialog = await screen.findByRole('dialog', { name: 'Koşul ekle' })
    await u.type(within(dialog).getByLabelText('Alan ara'), 'doğum')
    const fieldSelect = within(dialog).getByLabelText('Alan')
    expect(within(fieldSelect).queryByRole('option', { name: 'GANO (OBS)' })).not.toBeInTheDocument()
    await u.selectOptions(fieldSelect, 'Doğum yeri (il)')
    await u.type(within(dialog).getByLabelText('Seçenek ara'), 'kon')
    const options = within(dialog).getByRole('group', { name: 'Doğum yeri (il) seçenekleri' })
    expect(within(options).queryByLabelText('Ankara')).not.toBeInTheDocument()
    await u.click(within(options).getByLabelText('Konya'))
    await u.clear(within(dialog).getByLabelText('Seçenek ara'))
    await u.click(within(options).getByLabelText('Ankara'))
    expect(within(dialog).getByText('2 seçili')).toBeInTheDocument()
    await u.click(within(dialog).getByRole('button', { name: 'Ekle' }))

    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['birthProvince:in:42,6']))
    expect(screen.getByText('Doğum yeri (il): Konya, Ankara')).toBeInTheDocument()
  })

  it('shows the error in the dialog and sends nothing for invalid input', async () => {
    const calls = mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: onePage }) })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Koşul ekle' }))
    const dialog = await screen.findByRole('dialog', { name: 'Koşul ekle' })
    await u.selectOptions(within(dialog).getByLabelText('Alan'), 'Yaş')
    await u.selectOptions(within(dialog).getByLabelText('İşlem'), 'arasında')
    await u.type(within(dialog).getByLabelText('En az (yaş)'), '30')
    await u.type(within(dialog).getByLabelText('En çok (yaş)'), '20')
    await u.click(within(dialog).getByRole('button', { name: 'Ekle' }))

    expect(within(dialog).getByText('Alt sınır üst sınırdan büyük olamaz.')).toBeInTheDocument()
    expect(calls.filter((c) => c.key === 'GET /api/students').every((c) => !c.query.has('c'))).toBe(true)
  })

  it('reads conditions from the address bar, edits one from its chip and sends them to Excel too', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: onePage }),
      'GET /api/students/export': () => ({ status: 200, body: 'xlsx' }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim?k=gpa:gt:3.3&k=housing:empty&sinif=3')

    const chips = await screen.findByRole('list', { name: 'Özel filtre koşulları' })
    expect(await within(chips).findByText('GANO > 3,30')).toBeInTheDocument()
    expect(within(chips).getByText('Kaldığı yer: cevaplanmamış')).toBeInTheDocument()
    expect(calls.find((c) => c.key === 'GET /api/students')!.query.getAll('c')).toEqual(['gpa:gt:3.3', 'housing:empty'])

    await u.click(within(chips).getByRole('button', { name: /^GANO > 3,30.*düzenle/ }))
    const dialog = await screen.findByRole('dialog', { name: 'Koşulu düzenle' })
    expect(within(dialog).getByLabelText('Değer')).toHaveValue('3,3')
    await u.clear(within(dialog).getByLabelText('Değer'))
    await u.type(within(dialog).getByLabelText('Değer'), '3,5')
    await u.click(within(dialog).getByRole('button', { name: 'Kaydet' }))
    await waitFor(() => expect(lastList(calls).getAll('c')).toEqual(['gpa:gt:3.5', 'housing:empty']))

    await u.click(screen.getByRole('button', { name: "Excel'e aktar" }))
    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/students/export')).toBe(true))
    const exportQuery = calls.find((c) => c.key === 'GET /api/students/export')!.query
    expect(exportQuery.getAll('c')).toEqual(['gpa:gt:3.5', 'housing:empty'])
    expect(exportQuery.get('classYear')).toBe('3')

    await u.click(screen.getByRole('button', { name: 'Tümünü temizle' }))
    await waitFor(() => expect(lastList(calls).has('c')).toBe(false))
    expect(lastList(calls).get('classYear')).toBe('3')                 // hazır filtreler kalır
  })

  it('stops adding at the limit and shows the server message for a bad condition', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students': ({ query }) =>
        query.getAll('c').includes('foo:eq:1')
          ? { status: 400, body: { title: "Bilinmeyen filtre alanı: 'foo'.", status: 400 } }
          : { status: 200, body: emptyPage },
    })
    renderApp(`/ogrencilerim?${Array.from({ length: 9 }, () => 'k=gpa:gte:0').join('&')}&k=foo:eq:1`)

    expect(await screen.findByText("Bilinmeyen filtre alanı: 'foo'.")).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Koşul ekle' })).toBeDisabled()
    expect(screen.getByText('En fazla 10 koşul eklenebilir.')).toBeInTheDocument()
    expect(screen.getByText('foo:eq:1')).toBeInTheDocument()                         // bilinmeyen koşul ham haliyle, kaldırılabilir
  })
})
