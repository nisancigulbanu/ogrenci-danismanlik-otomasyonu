import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { StudentListItem, StudentPage } from '../../api/types'
import { activeFilterChips, advancedParams, parseGpa } from '../../lib/studentFilters'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const departmentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Yetkilisi', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
}
const provinces = {
  'GET /api/reference/provinces': () => ({ status: 200, body: [{ code: 6, name: 'Ankara' }, { code: 42, name: 'Konya' }] }),
}

function item(overrides: Partial<StudentListItem> = {}): StudentListItem {
  return {
    id: 1,
    studentNumber: '220201034',
    firstName: 'Mehmet',
    lastName: 'Yılmaz',
    classYear: 3,
    status: 'Active',
    isActive: true,
    canGraduate: false,
    gpa: 2.84,
    totalEcts: 128,
    advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    lastMeetingDate: null,
    requiresAttention: false,
    gpaAtRisk: false,
    graduationEcts: 240,
    formStatus: 'Submitted',
    formPercent: 100,
    scholarshipScore: 72,
    needsMealScholarship: true,
    ...overrides,
  }
}

/** Sorgu parametreleri → düz nesne (karşılaştırma için). */
function toObject(query: URLSearchParams): Record<string, string> {
  const result: Record<string, string> = {}
  query.forEach((value, key) => {
    result[key] = value
  })
  return result
}

function page(items: StudentListItem[]): StudentPage {
  return { items, totalCount: items.length, page: 1, pageSize: 20 }
}

beforeEach(() => {
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte'), revokeObjectURL: vi.fn() }))
})

describe('Öğrenci listesi: bilgi formu ve burs filtreleri (5.8)', () => {
  it('opens more filters, sends combined filters to the API, keeps them in the address bar and shows removable chips', async () => {
    const calls = mockFetch({ ...advisorSession, ...provinces, 'GET /api/students': () => ({ status: 200, body: page([item()]) }) })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Daha fazla filtre' }))
    const more = screen.getByRole('group', { name: 'Bilgi formu ve burs filtreleri' })
    await waitFor(() => expect(within(more).getAllByRole('option', { name: 'Ankara' })).toHaveLength(2))   // doğum yeri + ailenin ili
    await u.selectOptions(within(more).getByLabelText('Doğum yeri (il)'), 'Ankara')
    await u.selectOptions(within(more).getByLabelText('Kan grubu'), 'AB Rh+')
    await u.selectOptions(within(more).getByLabelText('Burs'), 'KYK bursu ya da kredisi alanlar')
    await u.click(within(more).getByLabelText('Şehit/gazi yakını'))
    await u.type(within(more).getByLabelText('Burs puanı en az'), '70{Enter}')

    await waitFor(() => {
      const last = calls.filter((c) => c.key === 'GET /api/students').at(-1)!
      expect(toObject(last.query)).toMatchObject({
        birthProvinceCode: '6',
        bloodType: 'AbPositive',
        scholarship: 'kyk',
        martyrOrVeteranRelative: 'true',
        scoreMin: '70',
      })
    })
    const chips = screen.getByRole('list', { name: 'Seçili filtreler' })
    expect(within(chips).getByText('Doğum yeri: Ankara')).toBeInTheDocument()
    expect(within(chips).getByText('Burs puanı en az 70')).toBeInTheDocument()

    await u.click(within(chips).getByRole('button', { name: /Kan grubu: AB Rh\+/ }))
    await waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query.has('bloodType')).toBe(false))
    // Danışman kendi öğrencilerini görür; danışman filtresi yok
    expect(screen.queryByLabelText('Danışman')).not.toBeInTheDocument()
  })

  it('reads filters from the address bar, opens the panel and ignores unknown values', async () => {
    const calls = mockFetch({ ...advisorSession, ...provinces, 'GET /api/students': () => ({ status: 200, body: page([item()]) }) })
    renderApp('/ogrencilerim?aileIli=42&form=taslak&kanGrubu=mor&ganoMin=3,5&yemekBursu=evet')

    expect(await screen.findByRole('group', { name: 'Bilgi formu ve burs filtreleri' })).toBeInTheDocument()
    const query = calls.find((c) => c.key === 'GET /api/students')!.query
    expect(query.get('familyProvinceCode')).toBe('42')
    expect(query.get('formStatus')).toBe('Draft')
    expect(query.get('gpaMin')).toBe('3.5')
    expect(query.get('needsMealScholarship')).toBe('true')
    expect(query.has('bloodType')).toBe(false)
  })

  it('shows the form status and scholarship score columns', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({
        status: 200,
        body: page([
          item(),
          item({ id: 2, firstName: 'Can', formStatus: 'NotStarted', formPercent: 0, scholarshipScore: null, needsMealScholarship: null }),
          item({ id: 3, firstName: 'Ece', formStatus: 'Draft', formPercent: 70, scholarshipScore: null, needsMealScholarship: null }),
        ]),
      }),
    })
    renderApp('/ogrencilerim')

    const mehmet = (await screen.findByText('Mehmet Yılmaz')).closest('tr')!
    expect(within(mehmet).getByText('Gönderildi')).toBeInTheDocument()
    expect(within(mehmet).getByText('72')).toBeInTheDocument()
    expect(within(mehmet).getByText('Yemek bursu')).toBeInTheDocument()
    const can = within(screen.getByText('Can Yılmaz').closest('tr')!)
    expect(can.getByText('Açılmadı')).toBeInTheDocument()
    expect(can.getByText('Form gönderilmedi')).toBeInTheDocument()
    const ece = within(screen.getByText('Ece Yılmaz').closest('tr')!)
    expect(ece.getByText('Taslak · %70')).toBeInTheDocument()
    expect(ece.getByText('Form gönderilmedi')).toBeInTheDocument()
  })

  it('exports exactly the filtered list to Excel without paging', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page([item()]) }),
      'GET /api/students/export': () => ({ status: 200, body: 'xlsx' }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim?sinif=3&sehitGazi=evet&sayfa=2')

    await u.click(await screen.findByRole('button', { name: /Excel'e aktar/ }))

    await waitFor(() => expect(URL.createObjectURL).toHaveBeenCalled())
    const exportQuery = calls.find((c) => c.key === 'GET /api/students/export')!.query
    expect(toObject(exportQuery)).toEqual({ classYear: '3', martyrOrVeteranRelative: 'true' })
  })

  it('lets the department head filter by advisor', async () => {
    const calls = mockFetch({
      ...departmentSession,
      'GET /api/advisors': () => ({
        status: 200,
        body: {
          items: [{ id: 7, staffCode: 'A7', title: 'Dr. Öğr. Üyesi', firstName: 'Ayşe', lastName: 'Kaya', email: 'a@x', isActive: true, activeStudentCount: 3 }],
          totalCount: 1,
          page: 1,
          pageSize: 100,
        },
      }),
      'GET /api/students': () => ({ status: 200, body: page([item()]) }),
    })
    const u = userEvent.setup()
    renderApp('/ogrenciler')

    await waitFor(() => expect(screen.getByRole('option', { name: 'Dr. Öğr. Üyesi Ayşe Kaya' })).toBeInTheDocument())
    await u.selectOptions(screen.getByLabelText('Danışman'), 'Dr. Öğr. Üyesi Ayşe Kaya')

    await waitFor(() => expect(calls.filter((c) => c.key === 'GET /api/students').at(-1)!.query.get('advisorId')).toBe('7'))
    expect(within(screen.getByRole('list', { name: 'Seçili filtreler' })).getByText('Danışman: Dr. Öğr. Üyesi Ayşe Kaya')).toBeInTheDocument()
  })
})

describe('filtre dönüşümleri', () => {
  it('turns Turkish address bar keys into API parameters', () => {
    expect(advancedParams(new URLSearchParams('dogumIli=6&burs=almiyor&puan=70&resmiEngel=evet&kanGrubu=0-'))).toMatchObject({
      birthProvinceCode: 6,
      scholarship: 'none',
      scoreMin: 70,
      reportedDisability: true,
      bloodType: 'ZeroNegative',
    })
    expect(advancedParams(new URLSearchParams('dogumIli=82&puan=150&resmiEngel=belki&danisman=x'))).toEqual(
      expect.objectContaining({ birthProvinceCode: undefined, scoreMin: undefined, reportedDisability: undefined, advisorId: undefined }),
    )
  })

  it('parses GPA with comma or dot', () => {
    expect(parseGpa('3,5')).toBe(3.5)
    expect(parseGpa('3.50')).toBe(3.5)
    expect(parseGpa('5')).toBeUndefined()
    expect(parseGpa('üç')).toBeUndefined()
  })

  it('labels chips with province and advisor names', () => {
    const chips = activeFilterChips(new URLSearchParams('dogumIli=6&danisman=7&yemekBursu=hayir'), {
      province: (code) => (code === 6 ? 'Ankara' : undefined),
      advisor: () => 'Dr. Ayşe Kaya',
    })
    expect(chips.map((c) => c.label)).toEqual(['Danışman: Dr. Ayşe Kaya', 'Doğum yeri: Ankara', 'Yemek bursu ihtiyacı yok'])
  })
})
