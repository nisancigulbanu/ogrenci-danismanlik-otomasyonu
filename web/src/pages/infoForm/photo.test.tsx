import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { photoFileError } from '../../lib/photo'
import { countries, provinces } from '../../test/infoFormFixtures'
import { emptyInfoForm, mockFetch, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
  'GET /api/reference/provinces': () => ({ status: 200, body: provinces }),
  'GET /api/reference/countries': () => ({ status: 200, body: countries }),
}

beforeEach(() => {
  // jsdom'da blob: adresi yok; fotoğrafın gösterildiğini bu sahte adresle denetleriz
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte-foto'), revokeObjectURL: vi.fn() }))
})

function fileInput() {
  return document.querySelector('input[type="file"]') as HTMLInputElement
}

describe('Fotoğraf (öğrenci)', () => {
  it('uploads a chosen photo immediately and shows it through the protected endpoint', async () => {
    const calls = mockFetch({
      ...studentSession,
      'PUT /api/student/photo': () => ({ status: 200, body: { uploadedAt: '2026-12-01T10:00:00Z', sizeBytes: 4 } }),
      'GET /api/student/photo': () => ({ status: 200, body: 'jpeg' }),
    })
    const fetchMock = vi.mocked(fetch)
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    expect(await screen.findByText('Fotoğraf yüklenmedi')).toBeInTheDocument()

    await u.upload(fileInput(), new File(['jpeg'], 'vesikalik.jpg', { type: 'image/jpeg' }))

    expect(await screen.findByRole('img', { name: 'Fotoğrafınız' })).toHaveAttribute('src', 'blob:sahte-foto')
    expect(screen.getByText('Fotoğrafınız kaydedildi.')).toBeInTheDocument()
    const put = fetchMock.mock.calls.find(([, init]) => (init as RequestInit | undefined)?.method === 'PUT')!
    const uploaded = (put[1] as RequestInit).body as FormData
    expect((uploaded.get('File') as File).name).toBe('vesikalik.jpg')
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
    expect(screen.getByRole('button', { name: 'Fotoğrafı kaldır' })).toBeInTheDocument()
  })

  it('rejects other formats and large files before uploading', async () => {
    const calls = mockFetch({ ...studentSession })
    const u = userEvent.setup({ applyAccept: false })
    renderApp('/bilgi-formum')
    await screen.findByText('Fotoğraf yüklenmedi')

    await u.upload(fileInput(), new File(['%PDF'], 'foto.pdf', { type: 'application/pdf' }))
    expect(screen.getByText('Fotoğraf JPG veya PNG biçiminde olmalıdır.')).toBeInTheDocument()

    await u.upload(fileInput(), new File([new Uint8Array(2 * 1024 * 1024 + 1)], 'buyuk.png', { type: 'image/png' }))
    expect(screen.getByText('Fotoğraf en fazla 2 MB olabilir.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'PUT /api/student/photo')).toBe(false)
  })

  it('removes the photo', async () => {
    const calls = mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: { ...emptyInfoForm(1, true), photoUploadedAt: '2026-12-01T10:00:00Z' } }),
      'GET /api/student/photo': () => ({ status: 200, body: 'jpeg' }),
      'DELETE /api/student/photo': () => ({ status: 204 }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByRole('button', { name: 'Fotoğrafı kaldır' }))

    expect(await screen.findByText('Fotoğraf yüklenmedi')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'DELETE /api/student/photo')).toBe(true)
  })

  it('hides the camera button when the browser has no camera access', async () => {
    mockFetch({ ...studentSession })
    renderApp('/bilgi-formum')
    await screen.findByText('Fotoğraf yüklenmedi')

    // jsdom'da navigator.mediaDevices yok
    expect(screen.queryByRole('button', { name: 'Kameradan çek' })).not.toBeInTheDocument()
  })
})

describe('fotoğraf ön kontrolü', () => {
  it('accepts jpeg and png up to 2 MB', () => {
    expect(photoFileError({ type: 'image/jpeg', size: 2 * 1024 * 1024 })).toBeNull()
    expect(photoFileError({ type: 'image/png', size: 10 })).toBeNull()
    expect(photoFileError({ type: 'image/gif', size: 10 })).toBe('Fotoğraf JPG veya PNG biçiminde olmalıdır.')
    expect(photoFileError({ type: 'image/png', size: 0 })).toBe('Fotoğraf dosyası boş.')
  })
})
