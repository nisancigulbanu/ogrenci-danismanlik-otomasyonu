import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { InfoFormDraftRequest, InfoFormRequest } from '../../api/types'
import { isValidNationalId, parseAmount, stepOfKey, toDraft, toRequest, validateFormat, validateSubmit } from '../../lib/infoForm'
import { draftForm, filledFields, filledForm, countries, provinces } from '../../test/infoFormFixtures'
import { emptyStudentDashboard, mockFetch, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
  'GET /api/reference/provinces': () => ({ status: 200, body: provinces }),
  'GET /api/reference/countries': () => ({ status: 200, body: countries }),
}

function group(name: string | RegExp, container: HTMLElement = document.body) {
  return within(within(container).getByRole('group', { name }))
}

function parentCard(title: string) {
  return screen.getByRole('heading', { name: title }).closest('section') as HTMLElement
}

/** Adım göstergesindeki düğme ("1 Kimlik ve iletişim Tamam"). */
function stepButton(title: RegExp) {
  return within(screen.getByRole('navigation', { name: 'Formun adımları' })).getByRole('button', { name: title })
}

const declaration = /doğru ve eksiksiz olarak doldurulduğunu beyan ederim/
const completeDraft = () => ({ ...draftForm(1, true), fields: filledFields, completion: { percent: 100, filled: 30, required: 30, missing: [] } })

describe('Bilgi formum (öğrenci, adım adım)', () => {
  it('saves the step as a draft and moves on to the next step', async () => {
    let sent: InfoFormDraftRequest | undefined
    mockFetch({
      ...studentSession,
      'PUT /api/student/info-form': ({ body }) => {
        sent = body as InfoFormDraftRequest
        return { status: 200, body: { ...draftForm(1, true), fields: sent.fields } }
      },
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.type(await screen.findByLabelText('Cep tel no *'), '0532 123 45 67')
    await u.selectOptions(screen.getByLabelText('Doğum yeri (il) *'), '42')
    await u.click(screen.getByRole('button', { name: 'Kaydet ve devam et' }))

    expect(await screen.findByText('Taslak kaydedildi. Formu son adımda gönderebilirsiniz.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Adres, sağlık ve özel durumlar' })).toBeInTheDocument()
    expect(stepButton(/Adres, sağlık/)).toHaveAttribute('aria-current', 'step')
    // Taslakta beyan yoktur; boş alanlar boş gider
    expect(sent).toEqual({ fields: expect.objectContaining({ mobilePhone: '0532 123 45 67', birthProvinceCode: 42, housing: null }) })
    expect(sent).not.toHaveProperty('declarationAccepted')
  })

  it('moves on without saving when nothing changed', async () => {
    const calls = mockFetch({ ...studentSession })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByRole('button', { name: 'Kaydet ve devam et' }))

    expect(screen.getByRole('heading', { name: 'Adres, sağlık ve özel durumlar' })).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('stays on the step when a value has the wrong format', async () => {
    const calls = mockFetch({ ...studentSession })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.type(await screen.findByLabelText('T.C. kimlik no'), '12345678951')
    await u.click(screen.getByRole('button', { name: 'Kaydet ve devam et' }))

    expect(screen.getByText('Geçerli bir T.C. kimlik numarası girin (11 hane).')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Kimlik ve iletişim' })).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('shows the state of every step and the overall percent', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/info-form': () => ({ status: 200, body: draftForm(1, true) }) })
    renderApp('/bilgi-formum')

    expect(await screen.findByText('Taslak · %93')).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Form doluluğu' })).toHaveAttribute('aria-valuenow', '93')
    expect(stepButton(/Kimlik ve iletişim/)).toHaveTextContent('Tamam')
    expect(stepButton(/Adres, sağlık/)).toHaveTextContent('1 eksik')
    expect(stepButton(/Burs değerlendirme/)).toHaveTextContent('1 eksik')
    expect(stepButton(/Özet ve gönder/)).toHaveTextContent('Taslak')
  })

  it('lists missing fields on the summary and keeps sending closed below 100 percent', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/info-form': () => ({ status: 200, body: draftForm(1, true) }) })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByRole('button', { name: /Özet ve gönder/ }))

    expect(screen.getByText('Engel durumu')).toBeInTheDocument()
    expect(screen.getByText('Araç sayısı')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Formu gönder' })).toBeDisabled()
    // Taslağın PDF'i yoktur
    expect(screen.queryByRole('button', { name: 'PDF indir' })).not.toBeInTheDocument()

    await u.click(screen.getAllByRole('button', { name: 'Bu adıma git' })[0])
    expect(screen.getByRole('heading', { name: 'Adres, sağlık ve özel durumlar' })).toBeInTheDocument()
  })

  it('sends a complete draft with the declaration', async () => {
    let sent: InfoFormRequest | undefined
    mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: completeDraft() }),
      'POST /api/student/info-form/submit': ({ body }) => {
        sent = body as InfoFormRequest
        return { status: 200, body: filledForm(1, true) }
      },
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Özet ve gönder/ }))
    expect(screen.getByText('Tüm zorunlu alanlar dolu.')).toBeInTheDocument()

    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))
    expect(screen.getByText('Bilgilerin doğruluğunu beyan etmeniz gerekiyor.')).toBeInTheDocument()
    await u.click(screen.getByLabelText(declaration))
    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))

    expect(await screen.findByText(/Formunuz gönderildi/)).toBeInTheDocument()
    expect(sent).toEqual({ fields: filledFields, declarationAccepted: true })
    expect(stepButton(/Özet ve gönder/)).toHaveTextContent('Gönderildi')
    expect(screen.getByText('%100 dolu')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Değişiklikleri gönder' })).toBeInTheDocument()
  })

  it('shows server field errors with links to their steps', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }),
      'POST /api/student/info-form/submit': () => ({
        status: 400,
        body: {
          title: 'Formda düzeltilmesi gereken alanlar var.',
          code: 'Validation',
          errors: {
            mobilePhone: 'Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).',
            'mother.phone': 'Geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).',
          },
        },
      }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Özet ve gönder/ }))

    await u.click(screen.getByLabelText(declaration))
    await u.click(screen.getByRole('button', { name: 'Değişiklikleri gönder' }))

    expect(await screen.findByText(/Formda düzeltilmesi gereken 2 alan var/)).toBeInTheDocument()
    expect(stepButton(/Kimlik ve iletişim/)).toHaveTextContent('Hatalı')
    await u.click(screen.getByRole('button', { name: '3. Anne-baba' }))
    expect(within(parentCard('Anne')).getByLabelText('Cep tel no')).toHaveAttribute('aria-invalid', 'true')
  })

  it('moves between the steps of a submitted form without saving', async () => {
    const calls = mockFetch({ ...studentSession, 'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }) })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.type(await screen.findByLabelText('Uyruğu'), 'x')
    await u.click(screen.getByRole('button', { name: 'Devam et' }))

    expect(screen.getByRole('heading', { name: 'Adres, sağlık ve özel durumlar' })).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('loads the saved form for editing', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }) })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    expect(await screen.findByLabelText('T.C. kimlik no')).toHaveValue('10000000146')
    expect(screen.getByLabelText('Doğum yeri (il) *')).toHaveValue('42')
    expect(screen.getByText(/İlk gönderim/)).toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: 'Devam et' }))
    expect(screen.getByLabelText('Önceki mezun olduğunuz okul')).toHaveValue('Konya Anadolu Lisesi')
    expect(screen.getByLabelText('Engel oranı (%) *')).toHaveValue('40')
    expect(group(/Şehit veya gazi çocuğu/).getByLabelText('Evet')).toBeChecked()
    await u.click(stepButton(/Aile ve ekonomik/))
    expect(screen.getByLabelText('Ailenizin ortalama aylık geliri (TL) *')).toHaveValue('25000,5')
    expect(screen.getByLabelText('Üniversitede (kent dışı) okuyan *')).toHaveValue('1')
    expect(screen.getByLabelText('Araba')).toBeChecked()
    expect(screen.getByLabelText('Dükkân')).not.toBeChecked()
    // Beyan her gönderimde yeniden istenir
    await u.click(stepButton(/Özet ve gönder/))
    expect(screen.getByLabelText(declaration)).not.toBeChecked()
  })

  it('asks the family city from the country list when the family lives abroad', async () => {
    let sent: InfoFormDraftRequest | undefined
    mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: draftForm(1, true) }),
      'PUT /api/student/info-form': ({ body }) => {
        sent = body as InfoFormDraftRequest
        return { status: 200, body: { ...draftForm(1, true), fields: sent.fields } }
      },
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByRole('button', { name: 'Kaydet ve devam et' }))
    // Varsayılan ülke Türkiye: il sorulur
    const country = await screen.findByLabelText('Ailenizin yaşadığı ülke *')
    expect(country).toHaveValue('TR')
    // Ülke boş bırakılamaz (boş gönderilince kayıtlı yurt dışı bilgisi sessizce geri gelirdi)
    expect(within(country).getAllByRole('option').map((o) => o.textContent)).toEqual(['Türkiye', 'Almanya', 'Azerbaycan'])
    await u.selectOptions(screen.getByLabelText('Ailenizin yaşadığı il *'), '6')

    // Yurt dışı: il yerine o ülkenin şehirleri listelenir, serbest yazım yok
    await u.selectOptions(screen.getByLabelText('Ailenizin yaşadığı ülke *'), 'DE')
    expect(screen.queryByLabelText('Ailenizin yaşadığı il *')).not.toBeInTheDocument()
    const city = screen.getByLabelText('Ailenizin yaşadığı şehir *')
    expect(within(city).getAllByRole('option').map((o) => o.textContent)).toEqual(['Seçiniz', 'Berlin', 'Köln'])
    await u.selectOptions(city, 'Köln')
    await u.click(screen.getByRole('button', { name: 'Kaydet ve devam et' }))

    await waitFor(() =>
      expect(sent?.fields).toEqual(expect.objectContaining({ familyCountryCode: 'DE', familyCity: 'Köln', familyProvinceCode: null })),
    )
  })

  it('asks about the parents relationship only when both are alive, and who is disabled in the family', async () => {
    mockFetch({
      ...studentSession,
      // Adım değişirken taslak kaydedilir; yanıt gönderilen alanları geri verir
      'PUT /api/student/info-form': ({ body }) => ({
        status: 200,
        body: { ...draftForm(1, true), fields: (body as InfoFormDraftRequest).fields },
      }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Anne-baba/ }))

    await u.click(group('Hayatta mı? *', parentCard('Anne')).getByLabelText('Evet'))
    await u.click(group('Hayatta mı? *', parentCard('Baba')).getByLabelText('Hayır'))
    // Vefat eden babanın telefon ve sosyal güvence alanları sorulmaz; birliktelik de sorulmaz
    expect(within(parentCard('Baba')).queryByLabelText('Cep tel no')).not.toBeInTheDocument()
    expect(within(parentCard('Baba')).queryByRole('group', { name: 'Sosyal güvencesi var mı?' })).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Anne-baba birlikte mi yaşıyor? *')).not.toBeInTheDocument()
    await u.click(group('Hayatta mı? *', parentCard('Baba')).getByLabelText('Evet'))
    expect(screen.getByLabelText('Anne-baba birlikte mi yaşıyor? *')).toBeInTheDocument()

    await u.click(stepButton(/Aile ve ekonomik/))
    await screen.findByLabelText('Ailenizin oturduğu ev *')
    await u.click(group(/Ailede engelli birey/).getByLabelText('Evet'))
    expect(screen.queryByLabelText('Kardeş: açıklama')).not.toBeInTheDocument()
    await u.click(within(screen.getByRole('group', { name: 'Kim? *' })).getByLabelText('Kardeş'))
    expect(screen.getByLabelText('Kardeş: açıklama')).toBeInTheDocument()
  })

  it('downloads the faculty form pdf of a submitted form', async () => {
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte-pdf'), revokeObjectURL: vi.fn() }))
    const calls = mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }),
      'GET /api/student/info-form/pdf': () => ({ status: 200, body: '%PDF' }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Özet ve gönder/ }))

    await u.click(screen.getByRole('button', { name: 'PDF indir' }))

    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/student/info-form/pdf')).toBe(true))
  })

  it('is listed in the student menu and reminded on the home page until filled', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/dashboard': () => ({ status: 200, body: emptyStudentDashboard }) })
    renderApp('/ana-sayfa')

    const reminder = await screen.findByText(/bilgi formunuzu henüz doldurmadınız/)
    expect(within(reminder.closest('div')!).getByRole('link', { name: 'Formu doldur' })).toHaveAttribute('href', '/bilgi-formum')
    expect(screen.getByRole('link', { name: 'Bilgi formum' })).toHaveAttribute('href', '/bilgi-formum')
  })

  it('reminds a draft on the home page with its percent', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/student/dashboard': () => ({ status: 200, body: emptyStudentDashboard }),
      'GET /api/student/info-form': () => ({ status: 200, body: draftForm(1, true) }),
    })
    renderApp('/ana-sayfa')

    expect(await screen.findByText(/Bilgi formunuz taslakta \(%93 dolu\)/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Forma devam et' })).toHaveAttribute('href', '/bilgi-formum')
  })

  it('does not remind on the home page once the form is submitted', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/student/dashboard': () => ({ status: 200, body: emptyStudentDashboard }),
      'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }),
    })
    renderApp('/ana-sayfa')

    await screen.findByRole('heading', { name: /Hoş geldiniz/ })
    await waitFor(() => expect(screen.queryByText(/henüz doldurmadınız/)).not.toBeInTheDocument())
  })
})

describe('Burslarım (öğrenci)', () => {
  it('adds an institution row immediately, separately from the form save', async () => {
    let sent: unknown
    const calls = mockFetch({
      ...studentSession,
      'POST /api/student/scholarships': ({ body }) => {
        sent = body
        return { status: 201, body: { id: 7, type: 'Other', name: 'Konya Büyükşehir Belediyesi', monthlyAmount: 1250.5, isRepayable: false } }
      },
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Burs değerlendirme/ }))
    await u.click(group(/Burs veya öğrenim kredisi alıyor musunuz/).getByLabelText('Evet'))

    const add = screen.getByRole('group', { name: 'Burs ekle' })
    await u.click(within(add).getByRole('button', { name: 'Burs ekle' }))
    expect(within(add).getByText('Burs türünü seçin.')).toBeInTheDocument()

    await u.selectOptions(within(add).getByLabelText('Tür'), 'Other')
    await u.type(within(add).getByLabelText('Kurum adı'), 'Konya Büyükşehir Belediyesi')
    await u.click(within(add).getByRole('group', { name: 'Geri ödemeli (kredi) mi?' }).querySelector('input[value="false"]')!)
    await u.type(within(add).getByLabelText('Aylık tutar (TL)'), '1.250,50')
    await u.click(within(add).getByRole('button', { name: 'Burs ekle' }))

    const rows = await screen.findByRole('list', { name: 'Burs ve krediler' })
    expect(within(rows).getByText('Konya Büyükşehir Belediyesi')).toBeInTheDocument()
    expect(rows).toHaveTextContent('1.250,5 TL / ay · burs (karşılıksız)')
    expect(sent).toEqual({ type: 'Other', institutionName: 'Konya Büyükşehir Belediyesi', monthlyAmount: 1250.5, isRepayable: false })
    // Form kaydedilmedi; satır ayrı uçtan eklendi
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('offers KYK options only while there is no KYK row and deletes a row after confirmation', async () => {
    const calls = mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }),
      'DELETE /api/student/scholarships/1': () => ({ status: 204 }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Burs değerlendirme/ }))

    const add = await screen.findByRole('group', { name: 'Burs ekle' })
    const typeOptions = () => Array.from(within(add).getByLabelText('Tür').querySelectorAll('option')).map((o) => o.textContent)
    expect(typeOptions()).not.toContain('KYK Bursu')
    expect(screen.getByText(/KYK Bursu ve KYK Öğrenim Kredisi aynı anda seçilemez/)).toBeInTheDocument()

    await u.click(screen.getByRole('button', { name: 'Sil: KYK Öğrenim Kredisi' }))
    await u.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Satırı sil' }))

    // Satır listeden kalkar (aynı metin artık "Tür" seçeneği olarak görünür)
    await waitFor(() => expect(within(screen.getByRole('list', { name: 'Burs ve krediler' })).queryByText('KYK Öğrenim Kredisi')).not.toBeInTheDocument())
    expect(calls.some((c) => c.key === 'DELETE /api/student/scholarships/1')).toBe(true)
    expect(typeOptions()).toEqual(expect.arrayContaining(['KYK Bursu', 'KYK Öğrenim Kredisi']))
  })

  it('asks to add rows when the student says yes but the list is empty', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({
        status: 200,
        body: { ...completeDraft(), fields: { ...filledFields, receivesScholarship: true }, scholarships: [] },
      }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await u.click(await screen.findByRole('button', { name: /Özet ve gönder/ }))

    await u.click(screen.getByLabelText(declaration))
    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))
    await u.click(screen.getByRole('button', { name: '5. Burs değerlendirme' }))

    expect(screen.getByText('Aldığınız burs ve kredileri aşağıdaki listeye ekleyin.')).toBeInTheDocument()
  })
})

describe('bilgi formu dönüşümleri', () => {
  it('parses Turkish amounts', () => {
    expect(parseAmount('25.000')).toBe(25000)
    expect(parseAmount('25000,50')).toBe(25000.5)
    expect(parseAmount(' 1 250 ')).toBe(1250)
    expect(parseAmount('yirmi')).toBeNaN()
  })

  it('round trips a saved form through the draft', () => {
    expect(toRequest({ ...toDraft(filledFields), declarationAccepted: true })).toEqual({ fields: filledFields, declarationAccepted: true })
  })

  it('lets a draft have empty fields but checks the declaration and scholarship rows before sending', () => {
    expect(validateFormat(toDraft(null))).toEqual({})
    const draft = { ...toDraft(filledFields), declarationAccepted: true }
    expect(validateSubmit(draft, 2)).toEqual({})
    expect(validateSubmit({ ...draft, declarationAccepted: false }, 2)).toEqual({
      declarationAccepted: 'Bilgilerin doğruluğunu beyan etmeniz gerekiyor.',
    })
    expect(validateSubmit({ ...draft, receivesScholarship: 'false' }, 2)).toHaveProperty('receivesScholarship')
  })

  it('knows the step of every server error key', () => {
    expect(stepOfKey('birthDate')).toBe(1)
    expect(stepOfKey('familyPhone')).toBe(2)
    expect(stepOfKey('mother.isAlive')).toBe(3)
    expect(stepOfKey('parentsRelationship')).toBe(3)
    expect(stepOfKey('siblingCount')).toBe(4)
    expect(stepOfKey('vehicleCount')).toBe(5)
    expect(stepOfKey('declarationAccepted')).toBe(6)
  })

  it('checks national id check digits like the server', () => {
    expect(isValidNationalId('10000000146')).toBe(true)
    expect(isValidNationalId('12345678950')).toBe(true)
    expect(isValidNationalId('12345678951')).toBe(false)
    expect(isValidNationalId('02345678950')).toBe(false)
    expect(isValidNationalId('1234567895')).toBe(false)
  })

  it('reports values that are not numbers', () => {
    const draft = { ...toDraft(filledFields), declarationAccepted: true, householdSize: 'dört' }
    expect(validateFormat(draft)).toEqual({ householdSize: 'Geçerli bir sayı girin.' })
  })
})
