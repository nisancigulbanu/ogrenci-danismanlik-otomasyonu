import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { InfoFormRequest } from '../../api/types'
import { isValidNationalId, parseAmount, toDraft, toRequest, validateDraft } from '../../lib/infoForm'
import { filledFields, filledForm, provinces } from '../../test/infoFormFixtures'
import { emptyInfoForm, emptyStudentDashboard, mockFetch, renderApp, session, user } from '../../test/utils'

const studentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
  }),
  'GET /api/reference/provinces': () => ({ status: 200, body: provinces }),
}

type User = ReturnType<typeof userEvent.setup>

function group(name: string | RegExp, container: HTMLElement = document.body) {
  return within(within(container).getByRole('group', { name }))
}

function parentCard(title: string) {
  return screen.getByRole('heading', { name: title }).closest('section') as HTMLElement
}

/** Yalnızca zorunlu alanları doldurur. */
async function fillRequired(u: User) {
  await u.selectOptions(screen.getByLabelText('Kaldığınız yer *'), 'KykDormitory')
  for (const question of [
    /Engel durumu/,
    /Kronik hastalığınız/,
    /Şehit veya gazi çocuğu/,
    /Yetiştirme yurdunda/,
    /Ailede engelli birey/,
    /Burs veya öğrenim kredisi alıyor musunuz/,
    /Raporu olmayan bir sağlık sorununuz/,
    /Milli sporcu/,
    /afetzede/,
  ]) {
    await u.click(group(question).getByLabelText('Hayır'))
  }
  await u.click(group('Hayatta mı? *', parentCard('Anne')).getByLabelText('Evet'))
  await u.click(group('Hayatta mı? *', parentCard('Baba')).getByLabelText('Hayır'))
  await u.type(screen.getByLabelText('Ailenizin ortalama aylık geliri (TL) *'), '25.000,50')
  await u.selectOptions(screen.getByLabelText('Ailenizin oturduğu ev *'), 'Rented')
  await u.type(screen.getByLabelText('Okul öncesi, ilköğretim ve ortaokulda okuyan *'), '0')
  await u.type(screen.getByLabelText('Lise ve açık öğretimde okuyan *'), '0')
  await u.type(screen.getByLabelText('Üniversitede (kent içi) okuyan *'), '1')
  await u.type(screen.getByLabelText('Üniversitede (kent dışı) okuyan *'), '0')
  await u.type(screen.getByLabelText('Toplam kardeş sayısı *'), '2')
  await u.selectOptions(screen.getByLabelText('Çalışıyor musunuz? *'), 'None')
  await u.type(screen.getByLabelText('Hanede yaşayan kişi sayısı (siz dahil) *'), '4')
}

describe('Bilgi formum (öğrenci)', () => {
  it('checks required fields before sending anything', async () => {
    const calls = mockFetch({ ...studentSession })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByRole('button', { name: 'Formu gönder' }))

    expect(screen.getByText(/Formda düzeltilmesi gereken \d+ alan var/)).toBeInTheDocument()
    expect(screen.getByText('Hanedeki kişi sayısı zorunludur.')).toBeInTheDocument()
    expect(screen.getByText('Bilgilerin doğruluğunu beyan etmeniz gerekiyor.')).toBeInTheDocument()
    expect(screen.getByLabelText('Kaldığınız yer *')).toHaveAttribute('aria-invalid', 'true')
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('sends the form with numbers and yes/no answers converted and shows the saved message', async () => {
    let sent: InfoFormRequest | undefined
    mockFetch({
      ...studentSession,
      'PUT /api/student/info-form': ({ body }) => {
        sent = body as InfoFormRequest
        return { status: 200, body: { ...emptyInfoForm(1, true), fields: sent.fields, submittedAt: '2026-12-01T10:00:00Z' } }
      },
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await screen.findByRole('button', { name: 'Formu gönder' })

    await fillRequired(u)
    await u.selectOptions(screen.getByLabelText('Doğum yeri (il)'), '42')
    await u.selectOptions(screen.getByLabelText('Kan grubu'), 'AbPositive')
    await u.type(screen.getByLabelText('T.C. kimlik no'), '10000000146')
    // Formdaki işaret kutusu: ailenin sahip olduğu araba
    await u.click(screen.getByLabelText('Araba'))
    // Vefat eden babanın telefon, sosyal güvence ve gelir alanları sorulmaz; ikisi hayatta olmadığı için birliktelik de sorulmaz
    expect(within(parentCard('Baba')).queryByLabelText('Cep tel no')).not.toBeInTheDocument()
    expect(within(parentCard('Baba')).queryByRole('group', { name: 'Sosyal güvencesi var mı?' })).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Anne-baba birlikte mi yaşıyor? *')).not.toBeInTheDocument()
    await u.click(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))

    expect(await screen.findByText(/Formunuz kaydedildi/)).toBeInTheDocument()
    expect(sent!.declarationAccepted).toBe(true)
    expect(sent!.fields).toMatchObject({
      housing: 'KykDormitory',
      birthProvinceCode: 42,
      bloodType: 'AbPositive',
      nationalId: '10000000146',
      hasReportedDisability: false,
      householdSize: 4,
      householdMonthlyIncome: 25000.5,
      siblingCount: 2,
      siblingsInUniversityInCity: 1,
      ownsCar: true,
      ownsShop: null,
      employment: 'None',
      receivesScholarship: false,
      mobilePhone: null,
      mother: { isAlive: true },
      father: { isAlive: false },
    })
    // Kayıttan sonra düğme "Değişiklikleri kaydet" olur
    expect(await screen.findByRole('button', { name: 'Değişiklikleri kaydet' })).toBeInTheDocument()
  })

  it('shows server field errors under the related fields', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }),
      'PUT /api/student/info-form': () => ({
        status: 400,
        body: {
          title: 'Formda düzeltilmesi gereken alanlar var.',
          code: 'Validation',
          errors: { mobilePhone: 'Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).', 'mother.phone': 'Geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).' },
        },
      }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await u.click(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }))

    expect(await screen.findByText('Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).')).toBeInTheDocument()
    expect(within(parentCard('Anne')).getByLabelText('Cep tel no')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByText('Formda düzeltilmesi gereken 2 alan var. Hatalar ilgili alanların altında gösteriliyor.')).toBeInTheDocument()
  })

  it('loads the saved form for editing', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }) })
    renderApp('/bilgi-formum')

    expect(await screen.findByLabelText('Önceki mezun olduğunuz okul')).toHaveValue('Konya Anadolu Lisesi')
    expect(screen.getByLabelText('T.C. kimlik no')).toHaveValue('10000000146')
    expect(screen.getByLabelText('Doğum yeri (il)')).toHaveValue('42')
    expect(screen.getByLabelText('Engel oranı (%) *')).toHaveValue('40')
    expect(screen.getByLabelText('Ailenizin ortalama aylık geliri (TL) *')).toHaveValue('25000,5')
    expect(screen.getByLabelText('Üniversitede (kent dışı) okuyan *')).toHaveValue('1')
    expect(screen.getByLabelText('Araba')).toBeChecked()
    expect(screen.getByLabelText('Dükkân')).not.toBeChecked()
    expect(group(/Şehit veya gazi çocuğu/).getByLabelText('Evet')).toBeChecked()
    expect(screen.getByText(/İlk gönderim/)).toBeInTheDocument()
    // Beyan her kaydetmede yeniden istenir
    expect(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/)).not.toBeChecked()
  })

  it('checks the national id and asks who the disabled family member is', async () => {
    const calls = mockFetch({ ...studentSession })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await screen.findByRole('button', { name: 'Formu gönder' })

    await fillRequired(u)
    await u.type(screen.getByLabelText('T.C. kimlik no'), '12345678951')
    await u.click(group(/Ailede engelli birey/).getByLabelText('Evet'))
    // "Kardeş" seçilince açıklaması sorulur
    expect(screen.queryByLabelText('Kardeş: açıklama')).not.toBeInTheDocument()
    await u.click(within(screen.getByRole('group', { name: 'Kim?' })).getByLabelText('Kardeş'))
    expect(screen.getByLabelText('Kardeş: açıklama')).toBeInTheDocument()
    await u.click(within(screen.getByRole('group', { name: 'Kim?' })).getByLabelText('Kardeş'))
    await u.click(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))

    expect(screen.getByText('Geçerli bir T.C. kimlik numarası girin (11 hane).')).toBeInTheDocument()
    expect(screen.getByText('Engelli bireyin anne, baba ya da kardeş olduğunu işaretleyin.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'PUT /api/student/info-form')).toBe(false)
  })

  it('downloads the faculty form pdf once the form is saved', async () => {
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => 'blob:sahte-pdf'), revokeObjectURL: vi.fn() }))
    const calls = mockFetch({
      ...studentSession,
      'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }),
      'GET /api/student/info-form/pdf': () => ({ status: 200, body: '%PDF' }),
    })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')

    await u.click(await screen.findByRole('button', { name: 'PDF indir' }))

    await waitFor(() => expect(calls.some((c) => c.key === 'GET /api/student/info-form/pdf')).toBe(true))
  })

  it('has no pdf button before the form is filled', async () => {
    mockFetch({ ...studentSession })
    renderApp('/bilgi-formum')

    await screen.findByRole('button', { name: 'Formu gönder' })
    expect(screen.queryByRole('button', { name: 'PDF indir' })).not.toBeInTheDocument()
  })

  it('is listed in the student menu and reminded on the home page until filled', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/dashboard': () => ({ status: 200, body: emptyStudentDashboard }) })
    renderApp('/ana-sayfa')

    const reminder = await screen.findByText(/bilgi formunuzu henüz doldurmadınız/)
    expect(within(reminder.closest('div')!).getByRole('link', { name: 'Formu doldur' })).toHaveAttribute('href', '/bilgi-formum')
    expect(screen.getByRole('link', { name: 'Bilgi formum' })).toHaveAttribute('href', '/bilgi-formum')
  })

  it('does not remind on the home page once the form is filled', async () => {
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
    await screen.findByRole('button', { name: 'Formu gönder' })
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
    mockFetch({ ...studentSession })
    const u = userEvent.setup()
    renderApp('/bilgi-formum')
    await screen.findByRole('button', { name: 'Formu gönder' })

    await fillRequired(u)
    await u.click(group(/Burs veya öğrenim kredisi alıyor musunuz/).getByLabelText('Evet'))
    await u.click(screen.getByLabelText(/doğru ve eksiksiz olarak doldurulduğunu beyan ederim/))
    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))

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

  it('asks for parents relationship only when both parents are alive', () => {
    const draft = { ...toDraft(filledFields), declarationAccepted: true }
    expect(validateDraft(draft, 2)).toEqual({})
    expect(validateDraft({ ...draft, father: { ...draft.father, isAlive: 'true' } }, 2)).toEqual({
      parentsRelationship: 'Anne-babanın durumu zorunludur.',
    })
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
    expect(validateDraft(draft, 2)).toEqual({ householdSize: 'Geçerli bir sayı girin.' })
  })
})
