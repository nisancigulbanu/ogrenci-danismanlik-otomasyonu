import * as Sharing from 'expo-sharing'
import { fireEvent, renderRouter, screen, waitFor, within } from 'expo-router/testing-library'
import type { InfoFormDraftRequest, InfoFormRequest } from '../api/types'
import { studentDetailHandlers, advisorHomeHandlers, studentHomeHandlers } from './fixtures'
import { draftForm, filledFields, filledForm, provinces } from './infoFormFixtures'
import { mockFetch, ok, resetMobileState, session, user, type MockResult } from './utils'

type Handlers = Record<string, (request: { body: unknown }) => MockResult>

// Altmıştan fazla alanlı formun Jest'teki ilk çizimi varsayılan 1 sn bekleme süresini aşabiliyor
const slow = { timeout: 5_000 }

const studentHandlers: Handlers = {
  ...studentHomeHandlers,
  'POST /api/auth/refresh': () => ok(session()),
  'GET /api/reference/provinces': () => ok(provinces),
}

async function openAsStudent(url: string, handlers: Handlers = {}) {
  resetMobileState('R0')
  const calls = mockFetch({ ...studentHandlers, ...handlers })
  const app = await renderRouter('./src/app', { initialUrl: url })
  return { app, calls }
}

const choose = (group: string, option: string) => fireEvent.press(within(screen.getByLabelText(group)).getByLabelText(option))
/** Adım göstergesindeki düğme ("5. Burs değerlendirme: 1 eksik"). */
const stepButton = (title: RegExp) => screen.getByLabelText(title)
const declaration = /doğru ve eksiksiz olarak doldurulduğunu beyan ederim/
const completeDraft = () => ({ ...draftForm(1, true), fields: filledFields, completion: { percent: 100, filled: 30, required: 30, missing: [] } })
const echoDraft = ({ body }: { body: unknown }) => ok({ ...draftForm(1, true), fields: (body as InfoFormDraftRequest).fields })

describe('bilgi formu (öğrenci, adım adım)', () => {
  it('reminds on the home screen and opens the form', async () => {
    const { app } = await openAsStudent('/ogrenci')

    expect(await screen.findByText('Danışmanlık bilgi formunuzu henüz doldurmadınız.')).toBeTruthy()
    await fireEvent.press(screen.getByText('Formu doldur'))

    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/bilgi-formu'))
    expect(await screen.findByText('Kaydet ve devam et', {}, slow)).toBeTruthy()
  })

  it('reminds a draft with its percent on the home screen', async () => {
    await openAsStudent('/ogrenci', { 'GET /api/student/info-form': () => ok(draftForm(1, true)) })

    expect(await screen.findByText('Bilgi formunuz taslakta (%93 dolu); henüz göndermediniz.', {}, slow)).toBeTruthy()
    expect(screen.getByText('Forma devam et')).toBeTruthy()
  })

  it('saves the step as a draft with a province from the searchable list and moves on', async () => {
    let sent: InfoFormDraftRequest | undefined
    await openAsStudent('/ogrenci/bilgi-formu', {
      'PUT /api/student/info-form': (request) => {
        sent = request.body as InfoFormDraftRequest
        return echoDraft(request)
      },
    })

    await fireEvent.changeText(await screen.findByLabelText('Cep tel no *', {}, slow), '0532 123 45 67')
    await fireEvent.press(screen.getByLabelText('Doğum yeri (il) *: seçilmedi'))
    await fireEvent.changeText(screen.getByLabelText('İl ara'), 'kon')
    expect(screen.queryByLabelText('Ankara')).toBeNull()
    await fireEvent.press(screen.getByLabelText('Konya'))
    await fireEvent.press(screen.getByText('Kaydet ve devam et'))

    expect(await screen.findByText('Taslak kaydedildi. Formu son adımda gönderebilirsiniz.', {}, slow)).toBeTruthy()
    expect(screen.getByLabelText('Kaldığınız yer *')).toBeTruthy()
    expect(sent).toEqual({ fields: expect.objectContaining({ mobilePhone: '0532 123 45 67', birthProvinceCode: 42, housing: null }) })
  })

  it('stays on the step on a format error and saves an empty draft otherwise', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu', { 'PUT /api/student/info-form': echoDraft })

    await fireEvent.changeText(await screen.findByLabelText('T.C. kimlik no', {}, slow), '12345678951')
    await fireEvent.press(screen.getByText('Kaydet ve devam et'))
    expect(screen.getByText('Geçerli bir T.C. kimlik numarası girin (11 hane).')).toBeTruthy()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)

    await fireEvent.changeText(screen.getByLabelText('T.C. kimlik no'), '')
    await fireEvent.press(screen.getByText('Kaydet ve devam et'))
    // Boş alanlar taslakta serbesttir
    await waitFor(() => expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(true))
  })

  it('moves on without saving when nothing changed', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu')

    await fireEvent.press(await screen.findByText('Kaydet ve devam et', {}, slow))

    expect(await screen.findByLabelText('Kaldığınız yer *')).toBeTruthy()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('shows step states, the missing list and keeps sending closed below 100 percent', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu', { 'GET /api/student/info-form': () => ok(draftForm(1, true)) })

    expect(await screen.findByText('Taslak · %93', {}, slow)).toBeTruthy()
    expect(screen.getByText('%93 dolu')).toBeTruthy()
    expect(stepButton(/^1\. Kimlik ve iletişim: Tamam$/)).toBeTruthy()
    expect(stepButton(/^2\. Adres, sağlık ve özel durumlar: 1 eksik$/)).toBeTruthy()

    await fireEvent.press(stepButton(/^6\. Özet ve gönder/))
    const missing = await screen.findByTestId('missing-fields')
    expect(within(missing).getByText('Engel durumu')).toBeTruthy()
    expect(within(missing).getByText('Araç sayısı')).toBeTruthy()
    expect(screen.queryByText('PDF indir')).toBeNull()
    await fireEvent.press(screen.getByLabelText(declaration))
    await fireEvent.press(screen.getByText('Formu gönder'))
    expect(calls.some((c) => c.key === 'POST /api/student/info-form/submit')).toBe(false)

    await fireEvent.press(within(missing).getAllByText('Bu adıma git')[0])
    expect(await screen.findByLabelText('Kaldığınız yer *')).toBeTruthy()
  })

  it('sends a complete draft with the declaration', async () => {
    let sent: InfoFormRequest | undefined
    await openAsStudent('/ogrenci/bilgi-formu', {
      'GET /api/student/info-form': () => ok(completeDraft()),
      'POST /api/student/info-form/submit': ({ body }) => {
        sent = body as InfoFormRequest
        return ok(filledForm(1, true))
      },
    })
    await fireEvent.press(await screen.findByLabelText(/^6\. Özet ve gönder/, {}, slow))
    expect(await screen.findByText('Tüm zorunlu alanlar dolu.')).toBeTruthy()

    await fireEvent.press(screen.getByText('Formu gönder'))
    expect(screen.getByText('Bilgilerin doğruluğunu beyan etmeniz gerekiyor.')).toBeTruthy()
    await fireEvent.press(screen.getByLabelText(declaration))
    await fireEvent.press(screen.getByText('Formu gönder'))

    expect(await screen.findByText(/Formunuz gönderildi/, {}, slow)).toBeTruthy()
    expect(sent).toEqual({ fields: filledFields, declarationAccepted: true })
    expect(await screen.findByText('Değişiklikleri gönder', {}, slow)).toBeTruthy()
  })

  it('shows server field errors with a way back to their step', async () => {
    await openAsStudent('/ogrenci/bilgi-formu', {
      'GET /api/student/info-form': () => ok(filledForm(1, true)),
      'POST /api/student/info-form/submit': () => ({
        status: 400,
        body: { title: 'Formda düzeltilmesi gereken alanlar var.', errors: { mobilePhone: 'Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).' } },
      }),
    })
    await fireEvent.press(await screen.findByLabelText(/^6\. Özet ve gönder/, {}, slow))

    await fireEvent.press(await screen.findByLabelText(declaration))
    await fireEvent.press(screen.getByText('Değişiklikleri gönder'))

    expect(await screen.findByText(/Hatalı adımlar: 1\. Kimlik ve iletişim/, {}, slow)).toBeTruthy()
    await fireEvent.press(screen.getByText('1. adımdaki hataya git'))
    expect(await screen.findByText('Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).')).toBeTruthy()
  })

  it('moves between the steps of a submitted form without saving and loads its values', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu', { 'GET /api/student/info-form': () => ok(filledForm(1, true)) })

    expect(await screen.findByLabelText('T.C. kimlik no', {}, slow)).toHaveProp('value', '10000000146')
    await fireEvent.changeText(screen.getByLabelText('Uyruğu'), 'x')
    await fireEvent.press(screen.getByText('Devam et'))

    expect(await screen.findByLabelText('Önceki mezun olduğunuz okul')).toHaveProp('value', 'Konya Anadolu Lisesi')
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('asks about the parents relationship only when both are alive, and who is disabled in the family', async () => {
    await openAsStudent('/ogrenci/bilgi-formu', { 'PUT /api/student/info-form': echoDraft })
    await fireEvent.press(await screen.findByLabelText(/^3\. Anne-baba/, {}, slow))

    await choose('Anne: hayatta mı? *', 'Evet')
    await choose('Baba: hayatta mı? *', 'Hayır')
    expect(screen.queryByLabelText('Baba: Cep tel no')).toBeNull()
    expect(screen.queryByLabelText('Baba: sosyal güvencesi var mı?')).toBeNull()
    expect(screen.queryByLabelText('Anne-baba birlikte mi yaşıyor? *')).toBeNull()
    await choose('Baba: hayatta mı? *', 'Evet')
    expect(screen.getByLabelText('Anne-baba birlikte mi yaşıyor? *')).toBeTruthy()

    await fireEvent.press(stepButton(/^4\. Aile ve ekonomik durum/))
    await screen.findByLabelText('Ailede engelli birey var mı? *', {}, slow)
    await choose('Ailede engelli birey var mı? *', 'Evet')
    expect(screen.queryByLabelText('Kardeş: açıklama')).toBeNull()
    await fireEvent.press(screen.getByLabelText('Kardeş'))
    expect(screen.getByLabelText('Kardeş: açıklama')).toBeTruthy()
  })

  it('opens the faculty form pdf of a submitted form from the summary', async () => {
    await openAsStudent('/ogrenci/bilgi-formu', { 'GET /api/student/info-form': () => ok(filledForm(1, true)) })
    await fireEvent.press(await screen.findByLabelText(/^6\. Özet ve gönder/, {}, slow))

    await fireEvent.press(await screen.findByText('PDF indir'))

    await waitFor(() => expect(Sharing.shareAsync).toHaveBeenCalledWith(expect.stringMatching(/ogrenci-bilgi-formu-\d+\.pdf$/), expect.objectContaining({ mimeType: 'application/pdf' })))
  })
})

describe('burslarım (öğrenci)', () => {
  it('adds a KYK row immediately and then hides the other KYK option', async () => {
    let sent: unknown
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu', {
      'POST /api/student/scholarships': ({ body }) => {
        sent = body
        return { status: 201, body: { id: 5, type: 'KykScholarship', name: 'KYK Bursu', monthlyAmount: 3000, isRepayable: false } }
      },
    })
    await fireEvent.press(await screen.findByLabelText(/^5\. Burs değerlendirme/, {}, slow))
    await choose('Burs veya öğrenim kredisi alıyor musunuz? *', 'Evet')

    await fireEvent.press(screen.getByText('Burs ekle'))
    expect(screen.getByText('Burs türünü seçin.')).toBeTruthy()
    await choose('Eklenecek burs türü', 'KYK Bursu')
    await fireEvent.changeText(screen.getByLabelText('Aylık tutar (TL)'), '3.000')
    await fireEvent.press(screen.getByText('Burs ekle'))

    expect(await screen.findByTestId('scholarship-row')).toBeTruthy()
    expect(sent).toEqual({ type: 'KykScholarship', institutionName: null, monthlyAmount: 3000, isRepayable: null })
    expect(within(screen.getByLabelText('Eklenecek burs türü')).queryByLabelText('KYK Öğrenim Kredisi')).toBeNull()
    expect(screen.getByText(/aynı anda seçilemez/)).toBeTruthy()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('asks for institution name and burs/kredi choice for other institutions', async () => {
    await openAsStudent('/ogrenci/bilgi-formu')
    await fireEvent.press(await screen.findByLabelText(/^5\. Burs değerlendirme/, {}, slow))
    await choose('Burs veya öğrenim kredisi alıyor musunuz? *', 'Evet')

    await choose('Eklenecek burs türü', 'Başka kurum, vakıf veya belediye')
    await fireEvent.press(screen.getByText('Burs ekle'))

    expect(screen.getByText('Kurum adı zorunludur.')).toBeTruthy()
    expect(screen.getByText('Burs mu kredi mi olduğunu seçin.')).toBeTruthy()
    expect(screen.getByText('Aylık tutar zorunludur.')).toBeTruthy()
  })

  it('deletes a row after confirmation', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu', {
      'GET /api/student/info-form': () => ok(filledForm(1, true)),
      'DELETE /api/student/scholarships/2': () => ({ status: 204 }),
    })
    await fireEvent.press(await screen.findByLabelText(/^5\. Burs değerlendirme/, {}, slow))
    expect(await screen.findAllByTestId('scholarship-row', {}, slow)).toHaveLength(2)

    await fireEvent.press(screen.getByLabelText('Sil: Türkiye Diyanet Vakfı'))
    await fireEvent.press(screen.getByText('Satırı sil'))

    await waitFor(() => expect(screen.getAllByTestId('scholarship-row')).toHaveLength(1))
    expect(calls.some((c) => c.key === 'DELETE /api/student/scholarships/2')).toBe(true)
  })
})

describe('bilgi formu (danışman)', () => {
  const advisor = user({ userName: 'ayse.kaya', displayName: 'Dr. Öğr. Üyesi Ayşe Kaya', roles: ['Advisor'], studentId: null, advisorId: 1 })

  it('shows the student form read only, sections closed until opened', async () => {
    resetMobileState('R0')
    mockFetch({
      ...advisorHomeHandlers,
      ...studentDetailHandlers(),
      'POST /api/auth/refresh': () => ok(session(advisor)),
      'GET /api/students/1/info-form': () => ok(filledForm(1, false)),
    })
    await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })

    const view = await screen.findByTestId('info-form-view', {}, slow)
    expect(within(screen.getByTestId('info-form-priority')).getByText('Şehit veya gazi çocuğu')).toBeTruthy()
    expect(within(view).queryByText('%40 İşitme')).toBeNull()
    await fireEvent.press(within(view).getByLabelText('Sağlık ve özel durumlar'))
    expect(within(view).getByText('%40 İşitme')).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Kimlik, iletişim ve adres'))
    expect(within(view).getByText('10000000146')).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Baba'))
    expect(within(view).getByText('Vefat etti (2020)')).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Aile'))
    expect(within(view).getByText('Araba')).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Burs değerlendirme bilgileri'))
    const list = within(view).getByTestId('scholarship-list')
    expect(within(list).getByText('KYK Öğrenim Kredisi')).toBeTruthy()
    expect(within(list).getByText('Kredi')).toBeTruthy()
    expect(within(list).getByText('Türkiye Diyanet Vakfı')).toBeTruthy()

    // Fakülte formu PDF'i (6.1)
    await fireEvent.press(screen.getByText('PDF indir'))
    await waitFor(() => expect(Sharing.shareAsync).toHaveBeenCalledWith(expect.stringMatching(/\.pdf$/), expect.objectContaining({ mimeType: 'application/pdf' })))
  })

  it('says when the student has not opened the form', async () => {
    resetMobileState('R0')
    mockFetch({ ...advisorHomeHandlers, ...studentDetailHandlers(), 'POST /api/auth/refresh': () => ok(session(advisor)) })
    await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })

    expect(await screen.findByText('Öğrenci formu henüz açmadı.', {}, slow)).toBeTruthy()
    expect(screen.getByText('Açılmadı')).toBeTruthy()
    expect(screen.queryByText('PDF indir')).toBeNull()
  })

  it('shows a draft read only with its progress and missing fields, without pdf', async () => {
    resetMobileState('R0')
    mockFetch({
      ...advisorHomeHandlers,
      ...studentDetailHandlers(),
      'POST /api/auth/refresh': () => ok(session(advisor)),
      'GET /api/students/1/info-form': () => ok(draftForm(1, false)),
    })
    await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })

    const view = await screen.findByTestId('info-form-view', {}, slow)
    expect(within(view).getByText('Taslak · %93')).toBeTruthy()
    expect(within(view).getByText(/Taslak — öğrenci henüz göndermedi/)).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Eksik zorunlu alanlar (2)'))
    expect(within(view).getByText('Araç sayısı')).toBeTruthy()
    expect(screen.queryByText('PDF indir')).toBeNull()
  })
})
