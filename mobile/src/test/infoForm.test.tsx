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
    'Resmi (raporlu) bir engeliniz var mı? *',
    'Raporu olmayan bir sağlık sorununuz var mı? *',
    'Kronik bir hastalığınız ya da sürekli kullandığınız bir ilaç var mı? *',
    'Şehit veya gazi yakını mısınız? *',
    'Devlet korumasında / yetiştirme yurdunda mı büyüdünüz? *',
    'Milli sporcu musunuz? *',
    'Son bir yıl içinde afetzede oldunuz mu? *',
    'Ailenizde %40 ve üzeri engelli ya da bakıma muhtaç hasta biri var mı? *',
    'Burs veya kredi alıyor musunuz? *',
  ]) {
    await choose(question, 'Hayır')
  }
  await choose('Anne bilgileri: hayatta mı? *', 'Evet')
  await choose('Baba bilgileri: hayatta mı? *', 'Hayır')
  await fireEvent.changeText(screen.getByLabelText('Hanede yaşayan kişi sayısı (siz dahil) *'), '4')
  await fireEvent.changeText(screen.getByLabelText('Hanenin aylık toplam net geliri (TL) *'), '25.000')
  await choose('Ailenizin oturduğu ev *', 'Kira')
  await fireEvent.changeText(screen.getByLabelText('Kardeş sayısı *'), '2')
  await fireEvent.changeText(screen.getByLabelText('Üniversitede okuyan *'), '1')
  await fireEvent.changeText(screen.getByLabelText('Lisede okuyan *'), '0')
  await fireEvent.changeText(screen.getByLabelText('İlkokul veya ortaokulda okuyan *'), '0')
  await choose('Çalışma durumunuz *', 'Çalışmıyorum')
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
    // Vefat eden babanın telefonu sorulmaz; ikisi hayatta olmadığı için birliktelik de sorulmaz
    expect(screen.queryByLabelText('Baba bilgileri: Telefonu')).toBeNull()
    expect(screen.queryByLabelText('Anne-babanızın durumu *')).toBeNull()
    await fireEvent.press(screen.getByLabelText(/doğru olduğunu .* beyan ederim/))
    await fireEvent.press(screen.getByText('Formu gönder'))

    expect((await screen.findAllByText(/Formunuz kaydedildi/, {}, slow)).length).toBeGreaterThan(0)
    expect(sent!.declarationAccepted).toBe(true)
    expect(sent!.fields).toMatchObject({
      housing: 'KykDormitory',
      birthProvinceCode: 42,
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

    expect(await screen.findByLabelText('Mezun olduğunuz lise', {}, slow)).toHaveProp('value', 'Konya Anadolu Lisesi')
    await fireEvent.press(screen.getByLabelText(/doğru olduğunu .* beyan ederim/))
    await fireEvent.press(screen.getByText('Değişiklikleri kaydet'))

    expect(await screen.findByText('Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).', {}, slow)).toBeTruthy()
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
    await choose('Burs veya kredi alıyor musunuz? *', 'Evet')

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
    await choose('Burs veya kredi alıyor musunuz? *', 'Evet')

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
    expect(within(screen.getByTestId('info-form-priority')).getByText('Şehit/gazi yakını')).toBeTruthy()
    expect(within(view).queryByText('Evet, %40')).toBeNull()
    await fireEvent.press(within(view).getByLabelText('Sağlık ve özel durumlar'))
    expect(within(view).getByText('Evet, %40')).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Baba'))
    expect(within(view).getByText('Hayır (vefat 2020)')).toBeTruthy()
    await fireEvent.press(within(view).getByLabelText('Geliri, bursları ve diğer'))
    const list = within(view).getByTestId('scholarship-list')
    expect(within(list).getByText('KYK Öğrenim Kredisi')).toBeTruthy()
    expect(within(list).getByText('Kredi')).toBeTruthy()
    expect(within(list).getByText('Türkiye Diyanet Vakfı')).toBeTruthy()
  })

  it('says when the student has not filled the form', async () => {
    resetMobileState('R0')
    mockFetch({ ...advisorHomeHandlers, ...studentDetailHandlers(), 'POST /api/auth/refresh': () => ok(session(advisor)) })
    await renderRouter('./src/app', { initialUrl: '/danisman/ogrenciler/1' })

    expect(await screen.findByText('Öğrenci formu henüz doldurmadı.', {}, slow)).toBeTruthy()
  })
})
