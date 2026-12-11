import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, fireEvent, renderHook, screen, within } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useDocumentMutation } from './useDocumentMutation'
import type { DocumentCategoryDetail, DocumentCategoryItem, DocumentItem, DocumentList, StudentDocumentCategory } from '../../api/types'
import { categoryDateRange, checkFile, documentBadge, documentLabel, fileKindLabel, formatFileSize, submissionBadge } from '../../lib/documents'
import { mockFetch, mockXhrUpload, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
}
const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }

function doc(overrides: Partial<DocumentItem>): DocumentItem {
  return {
    id: 1,
    studentId: 1,
    studentNumber: '220201034',
    studentFirstName: 'Mehmet',
    studentLastName: 'Yılmaz',
    type: 'Petition',
    documentCategoryId: null,
    categoryName: null,
    description: null,
    fileName: 'ders_kaydi_dilekce.pdf',
    contentType: 'application/pdf',
    sizeBytes: 1200,
    uploadedAt: '2026-09-21T09:00:00Z',
    status: 'Reviewed',
    effectiveStatus: 'Reviewed',
    reviewNote: null,
    reviewedByName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    reviewedAt: '2026-09-22T09:00:00Z',
    replacesDocumentId: null,
    replacesFileName: null,
    replacedByDocumentId: null,
    canReview: false,
    canDelete: false,
    canReplace: false,
    isArchived: false,
    ...overrides,
  }
}

function list(items: DocumentItem[], overrides: Partial<DocumentList> = {}): { status: number; body: DocumentList } {
  return {
    status: 200,
    body: { items, totalCount: items.length, page: 1, pageSize: 10, canUpload: true, pendingCount: 0, maxPending: 10, ...overrides },
  }
}

const stajCategory: StudentDocumentCategory = {
  id: 12,
  name: 'Staj defteri',
  description: 'Kurum onay sayfasıyla',
  opensOn: '2026-12-01',
  closesOn: '2026-12-31',
  state: 'Open',
  status: 'NotSubmitted',
  canUpload: true,
}

const pdf = (name = 'staj_kabul_yazisi.pdf') => new File(['%PDF-1.4 sahte'], name, { type: 'application/pdf' })
const fileInput = () => screen.getByLabelText('Dosya seç') as HTMLInputElement
const choose = (file: File) => fireEvent.change(fileInput(), { target: { files: [file] } })

beforeEach(() => {
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte'), revokeObjectURL: vi.fn() }))
})

describe('öğrencinin belge ekranı', () => {
  it('shows the upload form and uploaded documents like the design', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/documents': () =>
        list([
          doc({ id: 1 }),
          doc({ id: 2, fileName: 'calisma_plani.pdf', type: 'Other', description: 'Haftalık plan', status: 'Pending', effectiveStatus: 'Pending', canDelete: true }),
          doc({
            id: 3,
            fileName: 'muafiyet_talebi.jpg',
            type: 'CourseExemption',
            status: 'CorrectionRequested',
            effectiveStatus: 'CorrectionRequested',
            reviewNote: 'Transkript eksik.',
            canReplace: true,
          }),
        ]),
    })

    renderApp('/belgelerim')

    expect(await screen.findByRole('heading', { name: 'Belgelerim' })).toBeInTheDocument()
    expect(await screen.findByRole('heading', { name: 'Yeni belge yükle' })).toBeInTheDocument()
    expect(screen.getByText('PDF, JPG veya PNG · en fazla 10 MB')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'bilgisayarınızdan seçin' })).toBeInTheDocument()

    const rows = within(screen.getByRole('heading', { name: 'Yüklediğim belgeler' }).closest('section')!).getAllByRole('row')
    expect(rows[1]).toHaveTextContent('ders_kaydi_dilekce.pdf')
    expect(rows[1]).toHaveTextContent('Dilekçe')
    expect(rows[1]).toHaveTextContent('21 Eyl 2026')
    expect(rows[1]).toHaveTextContent('İncelendi')
    expect(within(rows[1]!).getByRole('button', { name: 'ders_kaydi_dilekce.pdf dosyasını indir' })).toBeInTheDocument()
    expect(within(rows[1]!).queryByRole('button', { name: 'Geri çek' })).not.toBeInTheDocument()

    expect(rows[2]).toHaveTextContent('Bekliyor')
    expect(rows[2]).toHaveTextContent('Haftalık plan')
    expect(within(rows[2]!).getByRole('button', { name: 'Geri çek' })).toBeInTheDocument()

    expect(rows[3]).toHaveTextContent('Düzeltme istendi')
    expect(rows[3]).toHaveTextContent('Danışman notu: Transkript eksik.')
    expect(within(rows[3]!).getByRole('button', { name: 'Düzeltilmiş sürümü yükle' })).toBeInTheDocument()
  })

  it('uploads to the requested category with progress and description', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/documents': () => list([]),
      'GET /api/student/document-categories': () => ({ status: 200, body: [stajCategory] }),
    })
    const uploads = mockXhrUpload(() => ({ status: 201, body: doc({ id: 9, status: 'Pending', effectiveStatus: 'Pending' }) }))

    renderApp('/belgelerim')

    await screen.findByRole('heading', { name: 'Yeni belge yükle' })
    // Açık kategori varsayılan seçimdir; "Diğer" de seçilebilir
    expect(screen.getByLabelText('Belge')).toHaveValue('cat:12')
    expect(within(screen.getByLabelText('Belge')).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Staj defteri (son gün 31 Ara 2026)',
      'Diğer (ne olduğunu açıklamaya yazın)',
    ])
    expect(screen.getByLabelText('Açıklama (isteğe bağlı)')).not.toBeRequired()
    fireEvent.change(screen.getByLabelText(/Açıklama/), { target: { value: '  Yaz stajı  ' } })
    choose(pdf())
    expect(screen.getByText('staj_kabul_yazisi.pdf')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))

    expect(await screen.findByText(/Belgeniz danışmanınıza iletildi/)).toBeInTheDocument()
    expect(uploads).toHaveLength(1)
    const body = uploads[0]!.body
    expect(uploads[0]!.url).toBe('/api/documents')
    expect(uploads[0]!.headers.Authorization).toBe('Bearer access-1')
    expect((body.get('file') as File).name).toBe('staj_kabul_yazisi.pdf')
    expect(body.get('categoryId')).toBe('12')
    expect(body.get('type')).toBe('Other')
    expect(body.get('description')).toBe('Yaz stajı')
    expect(body.get('replacesDocumentId')).toBeNull()
    expect(screen.queryByText('staj_kabul_yazisi.pdf')).not.toBeInTheDocument()
  })

  it('requires a description for Other, the only choice without categories', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([]) })
    const uploads = mockXhrUpload(() => ({ status: 201, body: doc({}) }))

    renderApp('/belgelerim')

    await screen.findByRole('heading', { name: 'Yeni belge yükle' })
    // Eski türler (staj, dilekçe, muafiyet) artık seçilemez
    expect(within(screen.getByLabelText('Belge')).getAllByRole('option')).toHaveLength(1)
    expect(screen.getByLabelText('Belge')).toHaveValue('Other')
    expect(screen.queryByRole('heading', { name: 'Danışmanınızın istediği belgeler' })).not.toBeInTheDocument()
    expect(screen.getByLabelText('Açıklama')).toBeRequired()
    choose(pdf())
    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))

    expect(await screen.findByText('"Diğer" için belgenin ne olduğunu yazın.')).toBeInTheDocument()
    expect(uploads).toHaveLength(0)
  })

  it('lists documents the advisor requested and picks the category to upload', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/documents': () => list([]),
      'GET /api/student/document-categories': () => ({
        status: 200,
        body: [
          stajCategory,
          { ...stajCategory, id: 13, name: 'Burs belgesi', description: null, status: 'Pending' },
          { ...stajCategory, id: 14, name: 'Transkript', description: null, opensOn: '2027-01-05', closesOn: '2027-01-20', state: 'Upcoming', canUpload: false },
        ],
      }),
    })

    renderApp('/belgelerim')

    const card = (await screen.findByRole('heading', { name: 'Danışmanınızın istediği belgeler' })).closest('section')!
    const rows = within(card).getAllByRole('listitem')
    expect(rows[0]).toHaveTextContent('Staj defteri')
    expect(rows[0]).toHaveTextContent('Yüklemedi')
    expect(rows[0]).toHaveTextContent('Son gün: 31 Ara 2026 · Kurum onay sayfasıyla')
    expect(rows[1]).toHaveTextContent('Bekliyor')
    expect(within(rows[1]!).getByRole('button', { name: 'Burs belgesi belgesini yükle' })).toHaveTextContent('Yeniden yükle')
    expect(rows[2]).toHaveTextContent('Yükleme 5 Oca 2027 tarihinde açılacak · son gün 20 Oca 2027')
    expect(within(rows[2]!).queryByRole('button')).not.toBeInTheDocument()

    fireEvent.click(within(rows[1]!).getByRole('button', { name: 'Burs belgesi belgesini yükle' }))
    expect(screen.getByLabelText('Belge')).toHaveValue('cat:13')
    // Henüz açılmamış kategori yükleme formunda yok
    expect(within(screen.getByLabelText('Belge')).queryByText(/Transkript/)).not.toBeInTheDocument()
  })

  it('shows past terms in the archive tab', async () => {
    const calls = mockFetch({
      ...studentSession,
      'GET /api/documents': ({ query }) =>
        query.get('scope') === 'Archive' ? list([doc({ id: 1, isArchived: true })]) : list([]),
      'GET /api/documents/archive-terms': () => ({
        status: 200,
        body: [{ academicYear: '2025-2026', season: 'Spring', label: '2025–2026 Bahar' }],
      }),
    })

    renderApp('/belgelerim')

    expect(await screen.findByText('Bu dönem belge yüklemediniz.')).toBeInTheDocument()
    expect(calls.find((c) => c.key === 'GET /api/documents')!.query.get('scope')).toBe('Current')
    fireEvent.click(screen.getByRole('tab', { name: 'Arşiv' }))

    const card = (await screen.findByRole('heading', { name: 'Arşivdeki belgelerim' })).closest('section')!
    expect(await within(card).findByText('ders_kaydi_dilekce.pdf')).toBeInTheDocument()
    expect(within(card).queryByRole('button', { name: 'Geri çek' })).not.toBeInTheDocument()

    fireEvent.change(await screen.findByLabelText('Dönem'), { target: { value: '2025-2026|Spring' } })
    await vi.waitFor(() =>
      expect(calls.some((c) => c.key === 'GET /api/documents' && c.query.get('academicYear') === '2025-2026' && c.query.get('season') === 'Spring')).toBe(true),
    )
  })

  it('rejects unsupported or too large files before uploading', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([]) })
    const uploads = mockXhrUpload(() => ({ status: 201, body: doc({}) }))

    renderApp('/belgelerim')

    await screen.findByRole('heading', { name: 'Yeni belge yükle' })
    choose(new File(['x'], 'odev.docx'))
    expect(await screen.findByText('Yalnızca PDF, JPG veya PNG dosyası yüklenebilir.')).toBeInTheDocument()

    const big = pdf('buyuk.pdf')
    Object.defineProperty(big, 'size', { value: 10 * 1024 * 1024 + 1 })
    choose(big)
    expect(await screen.findByText('Dosya en fazla 10 MB olabilir.')).toBeInTheDocument()
    expect(screen.queryByText('buyuk.pdf')).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))
    expect(await screen.findByText('Göndermek için bir dosya seçin.')).toBeInTheDocument()
    expect(uploads).toHaveLength(0)
  })

  it('accepts a dropped file and shows the server error', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([]) })
    mockXhrUpload(() => ({ status: 400, body: { title: 'Dosyanın içeriği uzantısıyla uyuşmuyor.' } }))

    renderApp('/belgelerim')

    const zone = (await screen.findByText('PDF, JPG veya PNG · en fazla 10 MB')).parentElement!
    fireEvent.change(screen.getByLabelText('Açıklama'), { target: { value: 'Burs formu' } })
    fireEvent.drop(zone, { dataTransfer: { files: [pdf('sahte.pdf')] } })
    expect(screen.getByText('sahte.pdf')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))

    expect(await screen.findByText('Dosyanın içeriği uzantısıyla uyuşmuyor.')).toBeInTheDocument()
  })

  it('cancels an upload in progress without an error', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([]) })
    const uploads = mockXhrUpload(() => new Promise(() => {}))

    renderApp('/belgelerim')

    await screen.findByRole('heading', { name: 'Yeni belge yükle' })
    fireEvent.change(screen.getByLabelText('Açıklama'), { target: { value: 'Burs formu' } })
    choose(pdf())
    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))
    expect(await screen.findByRole('progressbar', { name: 'Yükleme' })).toHaveAttribute('aria-valuenow', '50')
    expect(screen.getByText(/%50/)).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Yüklemeyi iptal et' }))

    await vi.waitFor(() => expect(uploads[0]!.aborted).toBe(true))
    expect(screen.queryByRole('progressbar')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('uploads a corrected version linked to the original', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/documents': () =>
        list([
          doc({
            id: 3,
            fileName: 'muafiyet_talebi.jpg',
            type: 'CourseExemption',
            status: 'CorrectionRequested',
            effectiveStatus: 'CorrectionRequested',
            reviewNote: 'Transkript eksik.',
            canReplace: true,
          }),
        ]),
    })
    const uploads = mockXhrUpload(() => ({ status: 201, body: doc({ id: 4 }) }))

    renderApp('/belgelerim')

    fireEvent.click(await screen.findByRole('button', { name: 'Düzeltilmiş sürümü yükle' }))
    expect(screen.getByRole('heading', { name: 'Düzeltilmiş sürümü yükle' })).toBeInTheDocument()
    expect(screen.getByText(/"muafiyet_talebi.jpg" belgesinin düzeltilmiş sürümünü/)).toHaveTextContent('Transkript eksik.')
    expect(screen.getByLabelText('Belge')).toBeDisabled()
    expect(screen.getByLabelText('Belge')).toHaveDisplayValue('Ders muafiyet talebi')

    choose(new File(['x'], 'muafiyet_v2.png', { type: 'image/png' }))
    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))

    await vi.waitFor(() => expect(uploads).toHaveLength(1))
    expect(uploads[0]!.body.get('replacesDocumentId')).toBe('3')
    expect(await screen.findByRole('heading', { name: 'Yeni belge yükle' })).toBeInTheDocument()
  })

  it('withdraws a pending document', async () => {
    let deleted = false
    mockFetch({
      ...studentSession,
      'GET /api/documents': () => list(deleted ? [] : [doc({ id: 2, status: 'Pending', effectiveStatus: 'Pending', canDelete: true })]),
      'DELETE /api/documents/2': () => {
        deleted = true
        return { status: 204 }
      },
    })

    renderApp('/belgelerim')

    fireEvent.click(await screen.findByRole('button', { name: 'Geri çek' }))
    const dialog = await screen.findByRole('dialog', { name: 'Belgeyi geri çek' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Geri çek' }))

    expect(await screen.findByText('Bu dönem belge yüklemediniz.')).toBeInTheDocument()
  })

  it('downloads a document with the authorized request', async () => {
    const calls = mockFetch({
      ...studentSession,
      'GET /api/documents': () => list([doc({ id: 1 })]),
      'GET /api/documents/1/file': () => ({ status: 200, body: 'pdf' }),
    })

    renderApp('/belgelerim')

    fireEvent.click(await screen.findByRole('button', { name: 'ders_kaydi_dilekce.pdf dosyasını indir' }))

    await vi.waitFor(() => expect(URL.createObjectURL).toHaveBeenCalled())
    const download = calls.find((c) => c.key === 'GET /api/documents/1/file')!
    expect(download.headers.Authorization).toBe('Bearer access-1')
  })

  it('explains when the pending limit is reached', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([], { canUpload: false, pendingCount: 10 }) })

    renderApp('/belgelerim')

    expect(await screen.findByText(/en fazla 10 belgeniz olabilir/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Danışmana gönder' })).toBeDisabled()
  })
})

describe('danışmanın belge ekranı', () => {
  const pending = doc({
    id: 5,
    studentId: 7,
    studentFirstName: 'Selin',
    studentLastName: 'Koç',
    studentNumber: '230201010',
    fileName: 'staj_defteri_imzali.pdf',
    type: 'Internship',
    status: 'Pending',
    effectiveStatus: 'Pending',
    replacesDocumentId: 4,
    replacesFileName: 'staj_defteri.pdf',
    canReview: true,
  })

  it('lists documents to review and marks one as reviewed', async () => {
    let reviewBody: unknown
    mockFetch({
      ...advisorSession,
      'GET /api/documents': ({ query }) => (query.get('view') === 'Pending' ? list([pending]) : list([])),
      'POST /api/documents/5/review': (request) => {
        reviewBody = request.body
        return { status: 200, body: { ...pending, status: 'Reviewed', effectiveStatus: 'Reviewed', canReview: false } }
      },
    })

    renderApp('/belgeler')

    const card = (await screen.findByRole('heading', { name: 'İncelenecek belgeler' })).closest('section')!
    const row = (await within(card).findAllByRole('row'))[1]!
    expect(within(row).getByRole('link', { name: 'Selin Koç' })).toHaveAttribute('href', '/ogrencilerim/7')
    expect(row).toHaveTextContent('Düzeltilmiş sürüm · önceki: staj_defteri.pdf')
    expect(row).toHaveTextContent('Staj belgesi')
    expect(within(row).getByRole('button', { name: 'staj_defteri_imzali.pdf dosyasını görüntüle' })).toBeInTheDocument()

    fireEvent.click(within(row).getByRole('button', { name: 'İncelendi' }))
    await vi.waitFor(() => expect(reviewBody).toEqual({ status: 'Reviewed', note: null }))
    expect(await screen.findByText('Bu dönem incelenmiş belge yok.')).toBeInTheDocument()
  })

  it('requires a note to request a correction', async () => {
    let reviewBody: unknown
    mockFetch({
      ...advisorSession,
      'GET /api/documents': ({ query }) => (query.get('view') === 'Pending' ? list([pending]) : list([])),
      'POST /api/documents/5/review': (request) => {
        reviewBody = request.body
        return { status: 200, body: pending }
      },
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('button', { name: 'Düzeltme iste' }))
    const dialog = await screen.findByRole('dialog', { name: 'Düzeltme iste' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Düzeltme iste' }))
    expect(await within(dialog).findByText('Öğrenciye neyin düzeltilmesi gerektiğini yazın.')).toBeInTheDocument()
    expect(reviewBody).toBeUndefined()

    fireEvent.change(within(dialog).getByLabelText('Öğrenciye açıklama'), { target: { value: 'İmza eksik.' } })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Düzeltme iste' }))
    await vi.waitFor(() => expect(reviewBody).toEqual({ status: 'CorrectionRequested', note: 'İmza eksik.' }))
  })

  it('opens a document in a new tab', async () => {
    const tab = { location: { href: '' }, close: vi.fn() }
    vi.spyOn(window, 'open').mockReturnValue(tab as unknown as Window)
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/documents': ({ query }) => (query.get('view') === 'Pending' ? list([pending]) : list([])),
      'GET /api/documents/5/file': () => ({ status: 200, body: 'pdf' }),
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('button', { name: 'staj_defteri_imzali.pdf dosyasını görüntüle' }))

    await vi.waitFor(() => expect(tab.location.href).toBe('blob:sahte'))
    expect(calls.find((c) => c.key === 'GET /api/documents/5/file')!.query.get('inline')).toBe('true')
  })
})

describe('danışmanın belge kategorileri', () => {
  const category: DocumentCategoryItem = {
    id: 12,
    name: 'Staj defteri',
    description: null,
    opensOn: '2026-12-01',
    closesOn: '2026-12-31',
    closedAt: null,
    state: 'Open',
    studentCount: 20,
    submittedCount: 12,
    pendingCount: 3,
    documentCount: 14,
    canEdit: true,
    canClose: true,
    canDelete: false,
    isArchived: false,
    canArchive: false,
  }
  const options = [
    { id: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', classYear: 3 },
    { id: 2, studentNumber: '230201012', firstName: 'Elif', lastName: 'Aydın', classYear: 2 },
    { id: 3, studentNumber: '230201015', firstName: 'Can', lastName: 'Öz', classYear: 2 },
  ]
  const detail: DocumentCategoryDetail = {
    category,
    students: [
      { studentId: 2, studentNumber: '230201012', firstName: 'Elif', lastName: 'Aydın', classYear: 2, status: 'NotSubmitted', lastUploadedAt: null, isActiveAdvisee: true },
      { studentId: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', classYear: 3, status: 'Reviewed', lastUploadedAt: '2026-12-03T09:00:00Z', isActiveAdvisee: true },
    ],
  }

  it('lists categories with counts and shows who submitted', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/document-categories': () => ({ status: 200, body: [category, { ...category, id: 13, name: 'Eski', state: 'Closed', canEdit: false, canClose: false, canDelete: true, documentCount: 0 }] }),
      'GET /api/document-categories/12': () => ({ status: 200, body: detail }),
    })

    renderApp('/belgeler')

    const card = (await screen.findByRole('heading', { name: 'Belge kategorilerim' })).closest('section')!
    const rows = await within(card).findAllByRole('listitem')
    expect(rows[0]).toHaveTextContent('Staj defteri')
    expect(rows[0]).toHaveTextContent('Açık')
    expect(rows[0]).toHaveTextContent('1 Ara 2026 – 31 Ara 2026 · 12/20 öğrenci yükledi · 3 belge incelenmeyi bekliyor')
    expect(within(rows[0]!).queryByRole('button', { name: 'Sil' })).not.toBeInTheDocument()
    expect(rows[1]).toHaveTextContent('Kapandı')
    expect(within(rows[1]!).queryByRole('button', { name: 'Düzenle' })).not.toBeInTheDocument()
    expect(within(rows[1]!).getByRole('button', { name: 'Sil' })).toBeInTheDocument()

    fireEvent.click(within(rows[0]!).getByRole('button', { name: 'Kim yükledi' }))
    const dialog = await screen.findByRole('dialog', { name: 'Staj defteri' })
    const studentRows = (await within(dialog).findAllByRole('row')).slice(1)
    expect(studentRows[0]).toHaveTextContent('Elif Aydın')
    expect(studentRows[0]).toHaveTextContent('Yüklemedi')
    expect(studentRows[1]).toHaveTextContent('İncelendi')
    expect(studentRows[1]).toHaveTextContent('3 Ara 2026')
  })

  it('opens a category for selected students', async () => {
    let body: unknown
    mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/document-categories/student-options': () => ({ status: 200, body: options }),
      'POST /api/document-categories': (request) => {
        body = request.body
        return { status: 201, body: detail }
      },
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('button', { name: 'Yeni kategori' }))
    const dialog = await screen.findByRole('dialog', { name: 'Yeni belge kategorisi' })
    await within(dialog).findByText(/Mehmet Yılmaz/)

    // Ad ve öğrenci zorunlu
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kategoriyi aç' }))
    expect(await within(dialog).findByText('Kategorinin adını yazın.')).toBeInTheDocument()
    expect(within(dialog).getByText('Kategorinin açılacağı en az bir öğrenci seçin.')).toBeInTheDocument()

    fireEvent.change(within(dialog).getByLabelText('Kategori adı'), { target: { value: '  Staj defteri ' } })
    fireEvent.change(within(dialog).getByLabelText('Açılış günü'), { target: { value: '2026-12-01' } })
    fireEvent.change(within(dialog).getByLabelText('Son gün'), { target: { value: '2026-12-31' } })
    // 2. sınıfları süzüp hepsini seç
    fireEvent.change(within(dialog).getByLabelText('Sınıf'), { target: { value: '2' } })
    expect(within(dialog).queryByText(/Mehmet Yılmaz/)).not.toBeInTheDocument()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Görünenlerin hepsini seç' }))
    expect(within(dialog).getByText(/2 öğrenci seçildi/)).toBeInTheDocument()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kategoriyi aç' }))

    await vi.waitFor(() =>
      expect(body).toEqual({ name: 'Staj defteri', description: null, opensOn: '2026-12-01', closesOn: '2026-12-31', studentIds: [2, 3] }),
    )
    await vi.waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('rejects a deadline before the opening day', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/document-categories/student-options': () => ({ status: 200, body: options }),
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('button', { name: 'Yeni kategori' }))
    const dialog = await screen.findByRole('dialog', { name: 'Yeni belge kategorisi' })
    await within(dialog).findByText(/Mehmet Yılmaz/)
    fireEvent.change(within(dialog).getByLabelText('Kategori adı'), { target: { value: 'A' } })
    fireEvent.change(within(dialog).getByLabelText('Açılış günü'), { target: { value: '2026-12-10' } })
    fireEvent.change(within(dialog).getByLabelText('Son gün'), { target: { value: '2026-12-01' } })
    fireEvent.click(within(dialog).getByRole('checkbox', { name: /Mehmet Yılmaz/ }))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kategoriyi aç' }))

    expect(await within(dialog).findByText('Son gün, açılış gününden önce olamaz.')).toBeInTheDocument()
  })

  it('edits a category keeping its students and closes one', async () => {
    let putBody: unknown
    let closed = false
    mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/document-categories': () => ({ status: 200, body: [category] }),
      'GET /api/document-categories/12': () => ({ status: 200, body: detail }),
      'GET /api/document-categories/student-options': () => ({ status: 200, body: options }),
      'PUT /api/document-categories/12': (request) => {
        putBody = request.body
        return { status: 200, body: detail }
      },
      'POST /api/document-categories/12/close': () => {
        closed = true
        return { status: 200, body: detail }
      },
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('button', { name: 'Düzenle' }))
    const dialog = await screen.findByRole('dialog', { name: 'Kategoriyi düzenle' })
    expect(await within(dialog).findByLabelText('Kategori adı')).toHaveValue('Staj defteri')
    expect(within(dialog).getByRole('checkbox', { name: /Mehmet Yılmaz/ })).toBeChecked()
    expect(within(dialog).getByRole('checkbox', { name: /Can Öz/ })).not.toBeChecked()
    fireEvent.click(within(dialog).getByRole('checkbox', { name: /Can Öz/ }))
    fireEvent.click(within(dialog).getByRole('button', { name: 'Kaydet' }))
    await vi.waitFor(() => expect(putBody).toMatchObject({ name: 'Staj defteri', studentIds: [2, 1, 3] }))

    await vi.waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    const card = screen.getByRole('heading', { name: 'Belge kategorilerim' }).closest('section')!
    fireEvent.click(within(card).getByRole('button', { name: 'Kapat' }))
    const confirm = await screen.findByRole('dialog', { name: 'Kategoriyi kapat' })
    fireEvent.click(within(confirm).getByRole('button', { name: 'Kategoriyi kapat' }))
    await vi.waitFor(() => expect(closed).toBe(true))
  })

  it('filters documents by category and opens the archive', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/document-categories': () => ({ status: 200, body: [category] }),
    })

    renderApp('/belgeler')

    await screen.findByRole('heading', { name: 'İncelenecek belgeler' })
    expect(calls.filter((c) => c.key === 'GET /api/documents').every((c) => c.query.get('scope') === 'Current')).toBe(true)
    fireEvent.click(await screen.findByRole('button', { name: 'Belgeleri göster' }))
    expect(screen.getByLabelText('Kategori')).toHaveValue('12')
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'GET /api/documents' && c.query.get('categoryId') === '12')).toBe(true))

    fireEvent.change(screen.getByLabelText('Kategori'), { target: { value: 'Other' } })
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'GET /api/documents' && c.query.get('type') === 'Other')).toBe(true))

    fireEvent.click(screen.getByRole('tab', { name: 'Arşiv' }))
    expect(await screen.findByRole('heading', { name: 'Arşivdeki belgeler' })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Arşiv' })).toHaveAttribute('aria-selected', 'true')
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'GET /api/documents' && c.query.get('scope') === 'Archive')).toBe(true))
  })

  it('fills category name with the "Ders kayıt formu" preset chip', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/document-categories/student-options': () => ({ status: 200, body: options }),
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('button', { name: 'Yeni kategori' }))
    const dialog = await screen.findByRole('dialog', { name: 'Yeni belge kategorisi' })
    fireEvent.click(await within(dialog).findByRole('button', { name: 'Ders kayıt formu' }))
    expect(within(dialog).getByLabelText('Kategori adı')).toHaveValue('Ders kayıt formu')
  })

  it('downloads archive zip and archives closed categories optionally', async () => {
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/documents': () => list([]),
      'GET /api/archive/summary': () => ({
        status: 200,
        body: {
          terms: [{ academicYear: '2026-2027', season: 'Fall', label: '2026-2027 Güz', startDate: '2026-09-14', endDate: '2027-01-15' }],
          activeStudentCount: 5,
          meetingNoteCount: 8,
          documentCount: 4,
          closedUnarchivedCategoryCount: 1,
          formerStudents: [],
        },
      }),
      'GET /api/archive/export': () => ({ status: 200, body: 'zip' }),
      'POST /api/archive/archive-closed-categories': () => ({ status: 200, body: { archivedCount: 1 } }),
    })

    renderApp('/belgeler')

    fireEvent.click(await screen.findByRole('tab', { name: 'Arşiv' }))
    const archiveCard = (await screen.findByRole('heading', { name: 'Dönem sonu arşivi (ZIP)' })).closest('section')!
    expect(await within(archiveCard).findByText(/5 öğrenci · 8 görüşme notu · 4 belge/)).toBeInTheDocument()

    fireEvent.click(within(archiveCard).getByRole('button', { name: 'Arşivi ZIP olarak indir' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'GET /api/archive/export')).toBe(true))
    expect(await within(archiveCard).findByText('Arşiv ZIP dosyası olarak indirildi.')).toBeInTheDocument()

    fireEvent.click(within(archiveCard).getByRole('button', { name: 'Kapanmış kategorileri arşive kaldır (1)' }))
    await vi.waitFor(() => expect(calls.some((c) => c.key === 'POST /api/archive/archive-closed-categories')).toBe(true))
    expect(await within(archiveCard).findByText('1 kapanmış belge kategorisi arşive kaldırıldı.')).toBeInTheDocument()
  })
})

describe('useDocumentMutation', () => {
  it('refreshes document lists, notifications and the student home after a change', async () => {
    const queryClient = new QueryClient()
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
    const { result } = renderHook(() => useDocumentMutation(() => Promise.resolve('ok')), {
      wrapper: ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>,
    })

    await act(() => result.current.mutateAsync(undefined))

    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toEqual(expect.arrayContaining([['documents'], ['document-categories'], ['notifications'], ['student-dashboard']]))
  })
})

describe('belge metinleri', () => {
  it('formats sizes, kinds and badges', () => {
    expect(formatFileSize(1.2 * 1024 * 1024)).toBe('1.2 MB')
    expect(formatFileSize(300)).toBe('1 KB')
    expect(fileKindLabel('foto.jpeg')).toBe('JPG')
    expect(fileKindLabel('a.pdf')).toBe('PDF')
    expect(documentBadge({ effectiveStatus: 'Replaced' })).toEqual({ label: 'Yerine yenisi gönderildi', tone: 'neutral' })
    expect(documentBadge({ effectiveStatus: 'CorrectionRequested' }).tone).toBe('warning')
    expect(documentBadge({ effectiveStatus: 'Reviewed' }).tone).toBe('success')
  })

  it('labels category documents by category name', () => {
    expect(documentLabel({ type: 'Category', categoryName: 'Staj defteri' })).toBe('Staj defteri')
    expect(documentLabel({ type: 'Other', categoryName: null, description: 'Transkript' })).toBe('Diğer: Transkript')
    expect(documentLabel({ type: 'Petition', categoryName: null })).toBe('Dilekçe')
    expect(categoryDateRange('2026-12-01', '2026-12-01')).toBe('1 Ara 2026')
    expect(submissionBadge('NotSubmitted')).toEqual({ label: 'Yüklemedi', tone: 'warning' })
  })

  it('checks files on the client', () => {
    expect(checkFile({ name: 'A.PDF', size: 10 })).toBeNull()
    expect(checkFile({ name: 'a.png', size: 0 })).toBe('Dosya boş.')
    expect(checkFile({ name: 'a.gif', size: 10 })).not.toBeNull()
    expect(checkFile({ name: 'a.pdf', size: 10 * 1024 * 1024 })).toBeNull()
    expect(checkFile({ name: 'a.pdf', size: 10 * 1024 * 1024 + 1 })).not.toBeNull()
  })
})
