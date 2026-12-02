import * as Sharing from 'expo-sharing'
import { fireEvent, renderRouter, screen, waitFor, within } from 'expo-router/testing-library'
import type { InfoFormRequest } from '../api/types'
import { studentDetailHandlers, advisorHomeHandlers, studentHomeHandlers } from './fixtures'
import { emptyForm, filledForm, provinces } from './infoFormFixtures'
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

/** Yalnızca zorunlu alanları doldurur. */
async function fillRequired() {
  await choose('Kaldığınız yer *', 'KYK yurdu')
  for (const question of [
    'Engel durumu: raporlu bir engeliniz var mı? *',
    'Kronik hastalığınız var mı? *',
    'Şehit veya gazi çocuğu musunuz? *',
    'Yetiştirme yurdunda kaldınız mı? *',
    'Ailede engelli birey var mı? *',
    'Burs veya öğrenim kredisi alıyor musunuz? *',
    'Raporu olmayan bir sağlık sorununuz var mı? *',
    'Milli sporcu musunuz? *',
    'Son bir yıl içinde afetzede oldunuz mu? *',
  ]) {
    await choose(question, 'Hayır')
  }
  await choose('Anne: hayatta mı? *', 'Evet')
  await choose('Baba: hayatta mı? *', 'Hayır')
  await fireEvent.changeText(screen.getByLabelText('Ailenizin ortalama aylık geliri (TL) *'), '25.000')
  await choose('Ailenizin oturduğu ev *', 'Kira')
  await fireEvent.changeText(screen.getByLabelText('Okul öncesi, ilköğretim ve ortaokulda okuyan *'), '0')
  await fireEvent.changeText(screen.getByLabelText('Lise ve açık öğretimde okuyan *'), '0')
  await fireEvent.changeText(screen.getByLabelText('Üniversitede (kent içi) okuyan *'), '0')
  await fireEvent.changeText(screen.getByLabelText('Üniversitede (kent dışı) okuyan *'), '1')
  await fireEvent.changeText(screen.getByLabelText('Toplam kardeş sayısı *'), '2')
  await choose('Çalışıyor musunuz? *', 'Çalışmıyorum')
  await fireEvent.changeText(screen.getByLabelText('Hanede yaşayan kişi sayısı (siz dahil) *'), '4')
}

describe('bilgi formu (öğrenci)', () => {
  it('reminds on the home screen and opens the form', async () => {
    const { app } = await openAsStudent('/ogrenci')

    expect(await screen.findByText('Danışmanlık bilgi formunuzu henüz doldurmadınız.')).toBeTruthy()
    await fireEvent.press(screen.getByText('Formu doldur'))

    await waitFor(() => expect(app.getPathname()).toBe('/ogrenci/bilgi-formu'))
    expect(await screen.findByText('Formu gönder', {}, slow)).toBeTruthy()
  })

  it('checks required fields before sending anything', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu')

    await fireEvent.press(await screen.findByText('Formu gönder', {}, slow))

    expect(screen.getAllByText(/Formda düzeltilmesi gereken \d+ alan var/).length).toBeGreaterThan(0)
    expect(screen.getByText('Hanedeki kişi sayısı zorunludur.')).toBeTruthy()
    expect(screen.getByText('Bilgilerin doğruluğunu beyan etmeniz gerekiyor.')).toBeTruthy()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('sends the form with a province chosen from the searchable list and shows the saved message', async () => {
    let sent: InfoFormRequest | undefined
    await openAsStudent('/ogrenci/bilgi-formu', {
      'PUT /api/student/info-form': ({ body }) => {
        sent = body as InfoFormRequest
        return ok({ ...emptyForm(1, true), fields: sent.fields, submittedAt: '2026-12-01T10:00:00Z' })
      },
    })
    await screen.findByText('Formu gönder', {}, slow)

    await fillRequired()
    await fireEvent.press(screen.getByLabelText('Doğum yeri (il): seçilmedi'))
    await fireEvent.changeText(screen.getByLabelText('İl ara'), 'kon')
    expect(screen.queryByLabelText('Ankara')).toBeNull()
    await fireEvent.press(screen.getByLabelText('Konya'))
    expect(screen.getByLabelText('Doğum yeri (il): Konya')).toBeTruthy()
    await fireEvent.changeText(screen.getByLabelText('T.C. kimlik no'), '10000000146')
    await fireEvent.press(screen.getByLabelText('Araba'))
    // Vefat eden babanın telefonu ve sosyal güvencesi sorulmaz; ikisi hayatta olmadığı için birliktelik de sorulmaz
    expect(screen.queryByLabelText('Baba: Cep tel no')).toBeNull()
    expect(screen.queryByLabelText('Baba: sosyal güvencesi var mı?')).toBeNull()
    expect(screen.queryByLabelText('Anne-baba birlikte mi yaşıyor? *')).toBeNull()
    await fireEvent.press(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await fireEvent.press(screen.getByText('Formu gönder'))

    expect((await screen.findAllByText(/Formunuz kaydedildi/, {}, slow)).length).toBeGreaterThan(0)
    expect(sent!.declarationAccepted).toBe(true)
    expect(sent!.fields).toMatchObject({
      nationalId: '10000000146',
      housing: 'KykDormitory',
      birthProvinceCode: 42,
      ownsCar: true,
      siblingsInUniversityOutOfCity: 1,
      householdSize: 4,
      householdMonthlyIncome: 25000,
      familyHome: 'Rented',
      employment: 'None',
      receivesScholarship: false,
      mother: { isAlive: true },
      father: { isAlive: false },
    })
    expect(await screen.findByText('Değişiklikleri kaydet', {}, slow)).toBeTruthy()
  })

  it('shows server field errors under the related fields', async () => {
    await openAsStudent('/ogrenci/bilgi-formu', {
      'GET /api/student/info-form': () => ok(filledForm(1, true)),
      'PUT /api/student/info-form': () => ({
        status: 400,
        body: { title: 'Formda düzeltilmesi gereken alanlar var.', errors: { mobilePhone: 'Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).' } },
      }),
    })

    expect(await screen.findByLabelText('Önceki mezun olduğunuz okul', {}, slow)).toHaveProp('value', 'Konya Anadolu Lisesi')
    expect(screen.getByLabelText('T.C. kimlik no')).toHaveProp('value', '10000000146')
    await fireEvent.press(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await fireEvent.press(screen.getByText('Değişiklikleri kaydet'))

    expect(await screen.findByText('Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).', {}, slow)).toBeTruthy()
  })

  it('checks the national id and asks who the disabled family member is', async () => {
    const { calls } = await openAsStudent('/ogrenci/bilgi-formu')
    await screen.findByText('Formu gönder', {}, slow)

    await fillRequired()
    await fireEvent.changeText(screen.getByLabelText('T.C. kimlik no'), '12345678951')
    await choose('Ailede engelli birey var mı? *', 'Evet')
    expect(screen.queryByLabelText('Kardeş: açıklama')).toBeNull()
    await fireEvent.press(screen.getByLabelText('Kardeş'))
    expect(screen.getByLabelText('Kardeş: açıklama')).toBeTruthy()
    await fireEvent.press(screen.getByLabelText('Kardeş'))
    await fireEvent.press(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await fireEvent.press(screen.getByText('Formu gönder'))

    expect(screen.getByText('Geçerli bir T.C. kimlik numarası girin (11 hane).')).toBeTruthy()
    expect(screen.getByText('Engelli bireyin anne, baba ya da kardeş olduğunu işaretleyin.')).toBeTruthy()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('opens the faculty form pdf only once the form is saved', async () => {
    await openAsStudent('/ogrenci/bilgi-formu', { 'GET /api/student/info-form': () => ok(filledForm(1, true)) })

    await fireEvent.press(await screen.findByText('PDF indir', {}, slow))

    await waitFor(() => expect(Sharing.shareAsync).toHaveBeenCalledWith(expect.stringMatching(/ogrenci-bilgi-formu-\d+\.pdf$/), expect.objectContaining({ mimeType: 'application/pdf' })))
  })

  it('has no pdf button before the form is filled', async () => {
    await openAsStudent('/ogrenci/bilgi-formu')

    await screen.findByText('Formu gönder', {}, slow)
    expect(screen.queryByText('PDF indir')).toBeNull()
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
    await screen.findByText('Formu gönder', {}, slow)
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
    await screen.findByText('Formu gönder', {}, slow)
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

  it('says when the student has not filled the form', async () => {
    resetMobileState('R0')
    mockFetch({ ...advisorHomeHandlers, ...studentDetailHandlers(), 'POST /api/auth/refresh': () => ok(session(advisor)) })
    await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })

    expect(await screen.findByText('Öğrenci formu henüz doldurmadı.', {}, slow)).toBeTruthy()
    expect(screen.queryByText('PDF indir')).toBeNull()
  })
})
