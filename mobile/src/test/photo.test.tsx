import * as ImagePicker from 'expo-image-picker'
import { File } from 'expo-file-system'
import { fireEvent, renderRouter, screen, waitFor } from 'expo-router/testing-library'
import { advisorHomeHandlers, studentDetailHandlers, studentHomeHandlers } from './fixtures'
import { emptyForm, filledForm, provinces } from './infoFormFixtures'
import { mockFetch, mockUpload, ok, resetMobileState, session, user, type MockResult } from './utils'

type Handlers = Record<string, (request: { body: unknown }) => MockResult>

const slow = { timeout: 5_000 }
const picker = ImagePicker as jest.Mocked<typeof ImagePicker>

async function openForm(handlers: Handlers = {}) {
  resetMobileState('R0')
  const calls = mockFetch({
    ...studentHomeHandlers,
    'POST /api/auth/refresh': () => ok(session()),
    'GET /api/reference/provinces': () => ok(provinces),
    ...handlers,
  })
  await renderRouter('./src/app', { initialUrl: '/ogrenci/bilgi-formu' })
  await screen.findByText('Kaydet ve devam et', {}, slow)
  return calls
}

const asset = (overrides: Partial<ImagePicker.ImagePickerAsset> = {}) =>
  ({ uri: 'file:///cache/foto.jpg', width: 600, height: 800, mimeType: 'image/jpeg', fileSize: 120_000, ...overrides }) as ImagePicker.ImagePickerAsset

describe('fotoğraf (öğrenci, mobil)', () => {
  it('uploads a photo chosen from the gallery with PUT, immediately', async () => {
    const uploads = mockUpload(() => ({ status: 200, body: { uploadedAt: '2026-12-01T10:00:00Z', sizeBytes: 120000 } }))
    picker.launchImageLibraryAsync.mockResolvedValueOnce({ canceled: false, assets: [asset()] })
    await openForm()
    expect(screen.getByText('Fotoğraf yüklenmedi')).toBeTruthy()

    await fireEvent.press(screen.getByText('Galeriden seç'))

    expect(await screen.findByText('Fotoğrafınız kaydedildi.')).toBeTruthy()
    expect(uploads).toHaveLength(1)
    expect(uploads[0].method).toBe('PUT')
    expect(uploads[0].url).toMatch(/\/api\/student\/photo$/)
    // Vesikalık oranında kırpma istenir
    expect(picker.launchImageLibraryAsync).toHaveBeenCalledWith(expect.objectContaining({ allowsEditing: true, aspect: [3, 4] }))
  })

  it('checks format and size before uploading', async () => {
    const uploads = mockUpload(() => ({ status: 200, body: {} }))
    picker.launchImageLibraryAsync.mockResolvedValueOnce({ canceled: false, assets: [asset({ fileSize: 3 * 1024 * 1024 })] })
    await openForm()

    await fireEvent.press(screen.getByText('Galeriden seç'))

    expect(await screen.findByText('Fotoğraf en fazla 2 MB olabilir.')).toBeTruthy()
    expect(uploads).toHaveLength(0)
  })

  it('explains when camera permission is denied', async () => {
    picker.requestCameraPermissionsAsync.mockResolvedValueOnce({ granted: false } as never)
    await openForm()

    await fireEvent.press(screen.getByText('Kameradan çek'))

    expect(await screen.findByText(/Kamera izni verilmedi/)).toBeTruthy()
    expect(picker.launchCameraAsync).not.toHaveBeenCalled()
  })

  it('shows the saved photo downloaded with the token and removes it', async () => {
    const calls = await openForm({
      'GET /api/student/info-form': () => ok({ ...emptyForm(1, true), photoUploadedAt: '2026-12-01T10:00:00Z' }),
      'DELETE /api/student/photo': () => ({ status: 204 }),
    })

    expect(await screen.findByTestId('photo-image', {}, slow)).toBeTruthy()
    const download = (File as unknown as { downloadFileAsync: jest.Mock }).downloadFileAsync
    expect(download).toHaveBeenCalledWith(expect.stringMatching(/\/api\/student\/photo$/), expect.anything(), expect.anything())

    await fireEvent.press(screen.getByText('Fotoğrafı kaldır'))
    await waitFor(() => expect(screen.queryByTestId('photo-image')).toBeNull())
    expect(calls.some((c) => c.key === 'DELETE /api/student/photo')).toBe(true)
  })
})

describe('fotoğraf (danışman, mobil)', () => {
  it('shows the student photo only when there is one', async () => {
    resetMobileState('R0')
    mockFetch({
      ...advisorHomeHandlers,
      ...studentDetailHandlers(),
      'POST /api/auth/refresh': () => ok(session(user({ roles: ['Advisor'], studentId: null, advisorId: 1 }))),
      'GET /api/students/1/info-form': () => ok({ ...filledForm(1, false), photoUploadedAt: '2026-12-01T10:00:00Z' }),
    })
    await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })

    expect(await screen.findByLabelText('Öğrencinin fotoğrafı', {}, slow)).toBeTruthy()
  })
})
