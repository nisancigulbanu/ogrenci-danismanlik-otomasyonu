import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { InfoFormRequest } from '../../api/types'
import { parseAmount, toDraft, toRequest, validateDraft } from '../../lib/infoForm'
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
    /Resmi \(raporlu\) bir engeliniz/,
    /Raporu olmayan bir sağlık sorununuz/,
    /Kronik bir hastalığınız/,
    /Şehit veya gazi yakını/,
    /Devlet korumasında/,
    /Milli sporcu/,
    /afetzede/,
    /Ailenizde %40/,
  ]) {
    await u.click(group(question).getByLabelText('Hayır'))
  }
  await u.click(group('Hayatta mı? *', parentCard('Anne bilgileri')).getByLabelText('Evet'))
  await u.click(group('Hayatta mı? *', parentCard('Baba bilgileri')).getByLabelText('Hayır'))
  await u.type(screen.getByLabelText('Hanede yaşayan kişi sayısı (siz dahil) *'), '4')
  await u.type(screen.getByLabelText('Hanenin aylık toplam net geliri (TL) *'), '25.000,50')
  await u.selectOptions(screen.getByLabelText('Ailenizin oturduğu ev *'), 'Rented')
  await u.type(screen.getByLabelText('Kardeş sayısı *'), '2')
  await u.type(screen.getByLabelText('Üniversitede okuyan *'), '1')
  await u.type(screen.getByLabelText('Lisede okuyan *'), '0')
  await u.type(screen.getByLabelText('İlkokul veya ortaokulda okuyan *'), '0')
  await u.selectOptions(screen.getByLabelText('Çalışma durumunuz *'), 'None')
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
    // Vefat eden babanın telefon ve gelir alanları sorulmaz; ikisi hayatta olmadığı için birliktelik de sorulmaz
    expect(within(parentCard('Baba bilgileri')).queryByLabelText('Telefonu')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Anne-babanızın durumu *')).not.toBeInTheDocument()
    await u.click(screen.getByLabelText(/doğru olduğunu .* beyan ederim/))
    await u.click(screen.getByRole('button', { name: 'Formu gönder' }))

    expect(await screen.findByText(/Formunuz kaydedildi/)).toBeInTheDocument()
    expect(sent!.declarationAccepted).toBe(true)
    expect(sent!.fields).toMatchObject({
      housing: 'KykDormitory',
      birthProvinceCode: 42,
      bloodType: 'AbPositive',
      hasReportedDisability: false,
      householdSize: 4,
      householdMonthlyIncome: 25000.5,
      siblingCount: 2,
      employment: 'None',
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

    await u.click(await screen.findByLabelText(/doğru olduğunu .* beyan ederim/))
    await u.click(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }))

    expect(await screen.findByText('Cep telefonu geçerli bir telefon numarası olmalıdır (ör. 0532 123 45 67).')).toBeInTheDocument()
    expect(within(parentCard('Anne bilgileri')).getByLabelText('Telefonu')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByText('Formda düzeltilmesi gereken 2 alan var. Hatalar ilgili alanların altında gösteriliyor.')).toBeInTheDocument()
  })

  it('loads the saved form for editing', async () => {
    mockFetch({ ...studentSession, 'GET /api/student/info-form': () => ({ status: 200, body: filledForm(1, true) }) })
    renderApp('/bilgi-formum')

    expect(await screen.findByLabelText('Mezun olduğunuz lise')).toHaveValue('Konya Anadolu Lisesi')
    expect(screen.getByLabelText('Doğum yeri (il)')).toHaveValue('42')
    expect(screen.getByLabelText('Engel oranı (%) *')).toHaveValue('40')
    expect(screen.getByLabelText('Hanenin aylık toplam net geliri (TL) *')).toHaveValue('25000,5')
    expect(group(/Şehit veya gazi yakını/).getByLabelText('Evet')).toBeChecked()
    expect(screen.getByText(/İlk gönderim/)).toBeInTheDocument()
    // Beyan her kaydetmede yeniden istenir
    expect(screen.getByLabelText(/doğru olduğunu .* beyan ederim/)).not.toBeChecked()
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
    expect(validateDraft(draft)).toEqual({})
    expect(validateDraft({ ...draft, father: { ...draft.father, isAlive: 'true' } })).toEqual({
      parentsRelationship: 'Anne-babanın durumu zorunludur.',
    })
  })

  it('reports values that are not numbers', () => {
    const draft = { ...toDraft(filledFields), declarationAccepted: true, householdSize: 'dört' }
    expect(validateDraft(draft)).toEqual({ householdSize: 'Geçerli bir sayı girin.' })
  })
})
