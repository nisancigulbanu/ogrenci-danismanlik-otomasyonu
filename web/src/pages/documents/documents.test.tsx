import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, fireEvent, renderHook, screen, within } from '@testing-library/react'
import type { ReactNode } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useDocumentMutation } from './useDocumentMutation'
import type { DocumentItem, DocumentList } from '../../api/types'
import { checkFile, documentBadge, fileKindLabel, formatFileSize } from '../../lib/documents'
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
    ...overrides,
  }
}

function list(items: DocumentItem[], overrides: Partial<DocumentList> = {}): { status: number; body: DocumentList } {
  return {
    status: 200,
    body: { items, totalCount: items.length, page: 1, pageSize: 10, canUpload: true, pendingCount: 0, maxPending: 10, ...overrides },
  }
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

  it('uploads with progress and sends type and description', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([]) })
    const uploads = mockXhrUpload(() => ({ status: 201, body: doc({ id: 9, status: 'Pending', effectiveStatus: 'Pending' }) }))

    renderApp('/belgelerim')

    await screen.findByRole('heading', { name: 'Yeni belge yükle' })
    fireEvent.change(screen.getByLabelText('Belge türü'), { target: { value: 'Internship' } })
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
    expect(body.get('type')).toBe('Internship')
    expect(body.get('description')).toBe('Yaz stajı')
    expect(body.get('replacesDocumentId')).toBeNull()
    expect(screen.queryByText('staj_kabul_yazisi.pdf')).not.toBeInTheDocument()
  })

  it('requires a description for the Other type', async () => {
    mockFetch({ ...studentSession, 'GET /api/documents': () => list([]) })
    const uploads = mockXhrUpload(() => ({ status: 201, body: doc({}) }))

    renderApp('/belgelerim')

    await screen.findByRole('heading', { name: 'Yeni belge yükle' })
    fireEvent.change(screen.getByLabelText('Belge türü'), { target: { value: 'Other' } })
    expect(screen.getByLabelText('Açıklama')).toBeRequired()
    choose(pdf())
    fireEvent.click(screen.getByRole('button', { name: 'Danışmana gönder' }))

    expect(await screen.findByText('"Diğer" türü için belgenin ne olduğunu yazın.')).toBeInTheDocument()
    expect(uploads).toHaveLength(0)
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
    expect(screen.getByLabelText('Belge türü')).toBeDisabled()
    expect(screen.getByLabelText('Belge türü')).toHaveValue('CourseExemption')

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

    expect(await screen.findByText('Henüz belge yüklemediniz.')).toBeInTheDocument()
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
    expect(await screen.findByText('Henüz incelenmiş belge yok.')).toBeInTheDocument()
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

describe('useDocumentMutation', () => {
  it('refreshes document lists, notifications and the student home after a change', async () => {
    const queryClient = new QueryClient()
    const invalidate = vi.spyOn(queryClient, 'invalidateQueries')
    const { result } = renderHook(() => useDocumentMutation(() => Promise.resolve('ok')), {
      wrapper: ({ children }: { children: ReactNode }) => <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>,
    })

    await act(() => result.current.mutateAsync(undefined))

    const keys = invalidate.mock.calls.map(([filters]) => filters?.queryKey)
    expect(keys).toEqual(expect.arrayContaining([['documents'], ['notifications'], ['student-dashboard']]))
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

  it('checks files on the client', () => {
    expect(checkFile({ name: 'A.PDF', size: 10 })).toBeNull()
    expect(checkFile({ name: 'a.png', size: 0 })).toBe('Dosya boş.')
    expect(checkFile({ name: 'a.gif', size: 10 })).not.toBeNull()
    expect(checkFile({ name: 'a.pdf', size: 10 * 1024 * 1024 })).toBeNull()
    expect(checkFile({ name: 'a.pdf', size: 10 * 1024 * 1024 + 1 })).not.toBeNull()
  })
})
