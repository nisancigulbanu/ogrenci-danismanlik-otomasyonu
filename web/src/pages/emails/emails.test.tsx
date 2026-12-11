import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type {
  EmailBatchDetail,
  EmailBatchItem,
  EmailPreview,
  EmailTemplateItem,
  SentToAdvisorItem,
  StudentDetail,
  StudentEmailItem,
  StudentPage,
} from '../../api/types'
import { batchSummary, insertPlaceholder } from '../../lib/emails'
import {
  emailStatus,
  emptyAppointmentsHandler,
  emptyDocumentsHandler,
  emptyStudentDashboard,
  mockFetch,
  myAdvisorEmails,
  renderApp,
  session,
  user,
} from '../../test/utils'

const advisorSession = { 'POST /api/auth/refresh': () => ({ status: 200, body: session() }) }
const departmentSession = {
  'POST /api/auth/refresh': () => ({
    status: 200,
    body: session(user({ userName: 'bolum.admin', displayName: 'Bölüm Yetkilisi', roles: ['DepartmentAdmin'], advisorId: null, departmentId: 1 })),
  }),
}

const page: StudentPage = {
  items: [
    {
      id: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', classYear: 3, status: 'Active', isActive: true,
      canGraduate: false, gpa: 3.4, totalEcts: 128, advisorName: null, lastMeetingDate: null, requiresAttention: false,
      gpaAtRisk: false, graduationEcts: 240, formStatus: 'Submitted', formPercent: 100, scholarshipScore: 72, needsMealScholarship: false,
    },
  ],
  totalCount: 12,
  page: 1,
  pageSize: 20,
}

const detail: StudentDetail = {
  id: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', departmentName: 'Bilgisayar Mühendisliği',
  facultyName: 'Mühendislik Fakültesi', classYear: 3, status: 'Active', isActive: true, email: '220201034@ogr.ornek.edu.tr',
  enrolledOn: '2022-09-01', educationType: 'Day', canGraduate: false, hasDisciplinaryPenalty: false, exceedsNormalDuration: false,
  gpa: 3.1, lastTermGpa: 3, gpaRiskThreshold: 2, totalEcts: 128, graduationEcts: 240, currentTermEcts: 0, currentTermLabel: null,
  termResults: [], advisor: null, obisLastSyncedAt: null, consentStatus: 'Given',
}

const detailHandlers = {
  'GET /api/students/1': () => ({ status: 200, body: detail }),
  'GET /api/students/1/meeting-notes': () => ({ status: 200, body: { items: [], totalCount: 0, page: 1, pageSize: 10, canCreate: true } }),
  'GET /api/students/1/alerts': () => ({ status: 200, body: { items: [], followUp: null, gpaThreshold: 2 } }),
  ...emptyDocumentsHandler,
  ...emptyAppointmentsHandler,
}

const builtIn: EmailTemplateItem = {
  key: 'builtin:gorusme', id: null, name: 'Görüşmeye çağrı', subject: 'Danışmanlık görüşmesi',
  body: 'Merhaba {ad},\n\nGörüşelim.', builtIn: true, updatedAt: null,
}
const own: EmailTemplateItem = { key: '7', id: 7, name: 'Staj', subject: 'Staj', body: 'Merhaba {ad}', builtIn: false, updatedAt: '2026-12-01T09:00:00Z' }

const preview: EmailPreview = {
  studentCount: 12, messageCount: 12, missingPersonalCount: 3, sampleStudentName: 'Mehmet Yılmaz',
  sampleSubject: 'Danışmanlık görüşmesi', sampleBody: 'Merhaba Mehmet,\n\nGörüşelim.\n\n—\nBu mail ...',
}

const batch: EmailBatchItem = {
  id: 5, kind: 'Manual', subject: 'Danışmanlık görüşmesi', addressChoice: 'Personal', categoryName: null,
  createdAt: '2026-12-07T09:00:00Z', studentCount: 12, messageCount: 12, sentCount: 11, pendingCount: 0, failedCount: 1,
}

describe('mail yardımcıları (8.7)', () => {
  it('inserts a placeholder at the cursor, or at the end', () => {
    expect(insertPlaceholder('Merhaba ,', 'ad', 8, 8)).toEqual({ text: 'Merhaba {ad},', cursor: 12 })
    expect(insertPlaceholder('Merhaba', 'ad')).toEqual({ text: 'Merhaba{ad}', cursor: 11 })
    expect(insertPlaceholder('Merhaba XX', 'soyad', 8, 10).text).toBe('Merhaba {soyad}')
  })

  it('summarises a batch', () => {
    expect(batchSummary({ sentCount: 11, pendingCount: 0, failedCount: 1 })).toBe('11 gönderildi · 1 gönderilemedi')
    expect(batchSummary({ sentCount: 0, pendingCount: 4, failedCount: 0 })).toBe('0 gönderildi · 4 gönderiliyor')
  })
})

describe('mail gönderme: öğrenci listesi (8.7)', () => {
  it('previews and sends to the students matching the screen filters', async () => {
    const bodies: unknown[] = []
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page }),
      'GET /api/email-templates': () => ({ status: 200, body: [builtIn, own] }),
      'POST /api/emails/preview': ({ body }) => {
        bodies.push(body)
        return { status: 200, body: preview }
      },
      'POST /api/emails': ({ body }) => {
        bodies.push(body)
        return { status: 201, body: { ...batch, pendingCount: 12, sentCount: 0, failedCount: 0 } }
      },
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim?sinif=3&k=gpa:gt:3.3')

    await u.click(await screen.findByRole('button', { name: 'Mail gönder' }))
    const dialog = await screen.findByRole('dialog', { name: 'Mail gönder' })
    expect(within(dialog).getByText('Ekrandaki filtrelere uyan 12 öğrenci')).toBeInTheDocument()

    await u.selectOptions(await within(dialog).findByLabelText('Şablon'), 'Görüşmeye çağrı (hazır)')
    expect(within(dialog).getByLabelText('Konu')).toHaveValue('Danışmanlık görüşmesi')
    await u.click(within(dialog).getByRole('button', { name: 'Danışmanın unvanı ve adı alanını ekle' }))
    expect(within(dialog).getByLabelText('Metin')).toHaveValue('Merhaba {ad},\n\nGörüşelim.{danisman}')
    await u.click(within(dialog).getByRole('radio', { name: 'Kişisel mail' }))
    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))

    expect(await within(dialog).findByText(/3 öğrencinin bilgi formunda kişisel mail adresi yok/)).toBeInTheDocument()
    expect(within(dialog).getByText('Örnek: Mehmet Yılmaz için doldurulmuş hali')).toBeInTheDocument()
    const previewCall = calls.find((c) => c.key === 'POST /api/emails/preview')!
    expect(previewCall.query.get('classYear')).toBe('3')
    expect(previewCall.query.getAll('c')).toEqual(['gpa:gt:3.3'])
    expect(previewCall.query.has('page')).toBe(false)
    expect(bodies[0]).toEqual({
      subject: 'Danışmanlık görüşmesi',
      body: 'Merhaba {ad},\n\nGörüşelim.{danisman}',
      addressChoice: 'Personal',
      templateKey: 'builtin:gorusme',
      manualAddress: null,
      studentIds: null,
    })
    // Gidecek adresler aynı filtrelerle sorulur; toplu gönderimde adres elle girilemez (8.8)
    const recipientsCall = calls.filter((c) => c.key === 'POST /api/emails/recipients').at(-1)!
    expect(recipientsCall.query.get('classYear')).toBe('3')
    expect(within(dialog).queryByRole('button', { name: 'Adresi elle gir' })).not.toBeInTheDocument()

    await u.click(within(dialog).getByRole('button', { name: '12 öğrenciye gönder' }))
    expect(await screen.findByRole('dialog', { name: 'Mail gönderildi' })).toHaveTextContent('12 öğrenciye (12 adres)')
    expect(calls.find((c) => c.key === 'POST /api/emails')!.query.get('classYear')).toBe('3')
  })

  it('checks subject and body before asking the server', async () => {
    const calls = mockFetch({ ...advisorSession, 'GET /api/students': () => ({ status: 200, body: page }) })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Mail gönder' }))
    const dialog = await screen.findByRole('dialog', { name: 'Mail gönder' })
    expect(within(dialog).getByText('Danışmanlığınızdaki 12 öğrencinin tümü')).toBeInTheDocument()
    await u.click(await within(dialog).findByRole('button', { name: 'Önizle' }))

    expect(within(dialog).getByText('Mailin konusunu yazın.')).toBeInTheDocument()
    expect(within(dialog).getByText('Mailin metnini yazın.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'POST /api/emails/preview')).toBe(false)
  })

  it('shows that sending is off and keeps the send button disabled', async () => {
    mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page }),
      'GET /api/emails/status': () => ({ status: 200, body: { ...emailStatus, enabled: false } }),
      'POST /api/emails/preview': () => ({ status: 200, body: preview }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Mail gönder' }))
    const dialog = await screen.findByRole('dialog', { name: 'Mail gönder' })
    expect(await within(dialog).findByText(/Mail gönderimi şu anda kapalı/)).toBeInTheDocument()
    await u.type(within(dialog).getByLabelText('Konu'), 'Duyuru')
    await u.type(within(dialog).getByLabelText('Metin'), 'Merhaba')
    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))
    expect(await within(dialog).findByRole('button', { name: '12 öğrenciye gönder' })).toBeDisabled()
  })

  it('is not offered to the department head', async () => {
    mockFetch({ ...departmentSession, 'GET /api/students': () => ({ status: 200, body: page }) })
    renderApp('/ogrenciler')

    expect(await screen.findByRole('button', { name: "Excel'e aktar" })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Mail gönder' })).not.toBeInTheDocument()
  })

  it('opens the incomplete-form reminder shortcut with formIncomplete filter and template preselected', async () => {
    const bilgiFormu: EmailTemplateItem = {
      key: 'builtin:bilgi-formu',
      id: null,
      name: 'Eksik bilgi formu hatırlatma',
      subject: 'Bilgi formu tamamlama hatırlatması',
      body: 'Merhaba {ad}, formunuzun %{formDoluluk} kadarı dolu, %{formBos} kadarı boş.',
      builtIn: true,
      updatedAt: null,
    }
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/students': () => ({ status: 200, body: page }),
      'GET /api/email-templates': () => ({ status: 200, body: [builtIn, bilgiFormu, own] }),
      'POST /api/emails/preview': () => ({ status: 200, body: preview }),
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim')

    await u.click(await screen.findByRole('button', { name: 'Formu eksik olanlara mail' }))
    const dialog = await screen.findByRole('dialog', { name: 'Mail gönder' })
    expect(within(dialog).getByText('Bilgi formunu henüz göndermeyen öğrenciler (mevcut filtrelere uyanlar)')).toBeInTheDocument()
    await waitFor(() => expect(within(dialog).getByLabelText('Konu')).toHaveValue('Bilgi formu tamamlama hatırlatması'))
    expect(within(dialog).getByLabelText('Metin')).toHaveValue('Merhaba {ad}, formunuzun %{formDoluluk} kadarı dolu, %{formBos} kadarı boş.')

    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))
    const previewCall = calls.find((c) => c.key === 'POST /api/emails/preview')!
    expect(previewCall.query.get('formIncomplete')).toBe('true')
  })
})

describe('mail gönderme: öğrenci detayı (8.7)', () => {
  const mail: StudentEmailItem = {
    id: 3, kind: 'DeadlineReminder', subject: 'Hatırlatma: "Staj defteri" için son gün 9 Ara 2026', body: 'Merhaba Mehmet,',
    toAddress: '220201034@ogr.ornek.edu.tr', addressSource: 'School', status: 'Sent', createdAt: '2026-12-07T06:00:00Z',
    sentAt: '2026-12-07T06:00:10Z', advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
  }

  it('lists mails sent to the student and writes a new one to this student only', async () => {
    const bodies: unknown[] = []
    mockFetch({
      ...advisorSession,
      ...detailHandlers,
      'GET /api/students/1/emails': () => ({ status: 200, body: { items: [mail], totalCount: 1, page: 1, pageSize: 5 } }),
      'POST /api/emails/preview': ({ body }) => {
        bodies.push(body)
        return { status: 200, body: { ...preview, studentCount: 1, messageCount: 1, missingPersonalCount: 0 } }
      },
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim/1')

    expect(await screen.findByText(mail.subject)).toBeInTheDocument()
    expect(screen.getByText('Otomatik hatırlatma')).toBeInTheDocument()
    expect(screen.getByText('Gönderildi')).toBeInTheDocument()

    await u.click(screen.getByRole('button', { name: 'Mail gönder' }))
    const dialog = await screen.findByRole('dialog', { name: 'Mail gönder' })
    // Alıcı özeti ve gidecek adres listesi
    expect(within(dialog).getAllByText('Mehmet Yılmaz', { exact: false })).toHaveLength(2)
    expect(await within(dialog).findByText('220201034@ogr.ornek.edu.tr')).toBeInTheDocument()
    await u.type(within(dialog).getByLabelText('Konu'), 'Görüşme')
    await u.type(within(dialog).getByLabelText('Metin'), 'Merhaba')
    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))

    expect(await within(dialog).findByRole('button', { name: '1 öğrenciye gönder' })).toBeEnabled()
    expect(within(dialog).queryByText(/kişisel mail adresi yok/)).not.toBeInTheDocument()
    expect(bodies[0]).toMatchObject({ studentIds: [1], addressChoice: 'School', templateKey: null })
  })

  it('shows the addresses for the choice and lets the advisor type an address for one student', async () => {
    const recipientBodies: unknown[] = []
    const bodies: unknown[] = []
    mockFetch({
      ...advisorSession,
      ...detailHandlers,
      'POST /api/emails/recipients': ({ body }) => {
        recipientBodies.push(body)
        const both = (body as { addressChoice: string }).addressChoice === 'Both'
        return {
          status: 200,
          body: {
            studentCount: 1, messageCount: both ? 2 : 1, missingPersonalCount: 0,
            items: [{
              studentId: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz',
              addresses: [
                { address: '220201034@ogr.ornek.edu.tr', source: 'School' },
                ...(both ? [{ address: 'mehmet@example.com', source: 'Personal' }] : []),
              ],
            }],
          },
        }
      },
      'POST /api/emails/preview': ({ body }) => {
        bodies.push(body)
        return { status: 200, body: { ...preview, studentCount: 1, messageCount: 1, missingPersonalCount: 0 } }
      },
    })
    const u = userEvent.setup()
    renderApp('/ogrencilerim/1')

    await u.click(await screen.findByRole('button', { name: 'Mail gönder' }))
    const dialog = await screen.findByRole('dialog', { name: 'Mail gönder' })
    const list = await within(dialog).findByRole('list', { name: 'Gidecek adresler' })
    expect(within(list).getByText('Okul')).toBeInTheDocument()

    // Adres türü değişince liste kendiliğinden güncellenir
    await u.click(within(dialog).getByRole('radio', { name: 'İkisi' }))
    expect(await within(dialog).findByText('mehmet@example.com')).toBeInTheDocument()
    expect(within(dialog).getByText('Kişisel')).toBeInTheDocument()

    // Elle adres: alan kayıtlı ilk adresle dolu gelir, danışman değiştirir; adres türü seçimi kapanır
    await u.click(within(dialog).getByRole('button', { name: 'Adresi elle gir' }))
    const field = within(dialog).getByLabelText('Mail adresi')
    expect(field).toHaveValue('220201034@ogr.ornek.edu.tr')
    expect(within(dialog).getByRole('radio', { name: 'İkisi' })).toBeDisabled()
    await u.clear(field)
    await u.type(field, 'ben@gmail')
    await u.type(within(dialog).getByLabelText('Konu'), 'Görüşme')
    await u.type(within(dialog).getByLabelText('Metin'), 'Merhaba')
    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))
    expect(within(dialog).getByText('Geçerli bir mail adresi yazın (ör. ad@ornek.com).')).toBeInTheDocument()
    expect(bodies).toHaveLength(0)

    await u.type(field, '.com')
    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))
    expect(await within(dialog).findByText('Mail yalnızca elle girdiğiniz ben@gmail.com adresine gidecek.')).toBeInTheDocument()
    expect(bodies[0]).toMatchObject({ studentIds: [1], manualAddress: 'ben@gmail.com' })

    // Düzenle → kayıtlı adreslere dön: istek yine elle adressiz
    await u.click(within(dialog).getByRole('button', { name: 'Düzenle' }))
    await u.click(within(dialog).getByRole('button', { name: 'Kayıtlı adreslere dön' }))
    expect(await within(dialog).findByRole('list', { name: 'Gidecek adresler' })).toBeInTheDocument()
    await u.click(within(dialog).getByRole('button', { name: 'Önizle' }))
    await within(dialog).findByRole('button', { name: '1 öğrenciye gönder' })
    expect(bodies[1]).toMatchObject({ manualAddress: null, addressChoice: 'Both' })
  })

  it('shows the mails read-only to the department head', async () => {
    mockFetch({
      ...departmentSession,
      ...detailHandlers,
      'GET /api/students/1/emails': () => ({ status: 200, body: { items: [mail], totalCount: 1, page: 1, pageSize: 5 } }),
    })
    renderApp('/ogrenciler/1')

    expect(await screen.findByText(mail.subject)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Mail gönder' })).not.toBeInTheDocument()
  })
})

describe('öğrenciden danışmana mail (8.8)', () => {
  const studentSession = {
    'POST /api/auth/refresh': () => ({
      status: 200,
      body: session(user({ userName: '220201034', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 1, advisorId: null })),
    }),
    'GET /api/student/dashboard': () => ({ status: 200, body: emptyStudentDashboard }),
  }
  const sent: SentToAdvisorItem = {
    id: 9, subject: 'Ders kaydı', body: 'Hocam merhaba', advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya', status: 'Sent',
    createdAt: '2026-12-06T09:00:00Z', sentAt: '2026-12-06T09:00:10Z',
  }

  it('lists what the student wrote and sends a new mail to the advisor', async () => {
    const bodies: unknown[] = []
    mockFetch({
      ...studentSession,
      'GET /api/emails/to-advisor': () => ({ status: 200, body: { ...myAdvisorEmails, sentLast24Hours: 1, items: [sent] } }),
      'POST /api/emails/to-advisor': ({ body }) => {
        bodies.push(body)
        return { status: 201, body: { ...sent, id: 10, status: 'Pending' } }
      },
    })
    const u = userEvent.setup()
    renderApp('/ana-sayfa')

    const card = (await screen.findByRole('heading', { name: 'Danışmanıma mailler' })).closest('section')!
    expect(await within(card).findByText('Ders kaydı')).toBeInTheDocument()
    expect(within(card).getByText('Gönderildi')).toBeInTheDocument()

    await u.click(within(card).getByRole('button', { name: 'Mail yaz' }))
    const dialog = await screen.findByRole('dialog', { name: 'Danışmanıma mail' })
    expect(within(dialog).getByText('Dr. Öğr. Üyesi Ayşe Kaya')).toBeInTheDocument()
    expect(within(dialog).getByText(/kalan: 4/)).toBeInTheDocument()

    await u.click(within(dialog).getByRole('button', { name: 'Gönder' }))
    expect(within(dialog).getByText('Mailin konusunu yazın.')).toBeInTheDocument()
    expect(bodies).toHaveLength(0)

    await u.type(within(dialog).getByLabelText('Konu'), 'Staj')
    await u.type(within(dialog).getByLabelText('Metin'), 'Görüşebilir miyiz?')
    await u.click(within(dialog).getByRole('button', { name: 'Gönder' }))

    expect(await screen.findByRole('dialog', { name: 'Mail gönderildi' })).toBeInTheDocument()
    expect(bodies[0]).toEqual({ subject: 'Staj', body: 'Görüşebilir miyiz?' })
  })

  it('disables writing when the daily limit is reached', async () => {
    mockFetch({
      ...studentSession,
      'GET /api/emails/to-advisor': () => ({ status: 200, body: { ...myAdvisorEmails, sentLast24Hours: 5, items: [sent] } }),
    })
    renderApp('/ana-sayfa')

    expect(await screen.findByText(/24 saat içinde en fazla 5 mail/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Mail yaz' })).toBeDisabled()
  })

  it('shows the advisor the mails the student wrote in the student detail', async () => {
    const fromStudent: StudentEmailItem = {
      id: 4, kind: 'StudentToAdvisor', subject: 'Ders kaydı', body: 'Hocam merhaba', toAddress: 'ayse.kaya@ornek.edu.tr',
      addressSource: 'School', status: 'Sent', createdAt: '2026-12-06T09:00:00Z', sentAt: '2026-12-06T09:00:10Z',
      advisorName: 'Dr. Öğr. Üyesi Ayşe Kaya',
    }
    mockFetch({
      ...advisorSession,
      ...detailHandlers,
      'GET /api/students/1/emails': () => ({ status: 200, body: { items: [fromStudent], totalCount: 1, page: 1, pageSize: 5 } }),
    })
    renderApp('/ogrencilerim/1')

    expect(await screen.findByText('Ders kaydı')).toBeInTheDocument()
    expect(screen.getByText('Öğrenciden')).toBeInTheDocument()
    expect(screen.getByText(/Öğrenciden danışmana \(Dr. Öğr. Üyesi Ayşe Kaya\): ayse.kaya@ornek.edu.tr/)).toBeInTheDocument()
  })
})

describe('Mailler sayfası (8.7)', () => {
  it('lists sent batches and shows the recipients with failures first', async () => {
    const batchDetail: EmailBatchDetail = {
      batch,
      body: 'Merhaba {ad},',
      messages: [
        { id: 1, studentId: 2, studentNumber: '230201012', firstName: 'Elif', lastName: 'Şahin', toAddress: 'elif@example.com',
          addressSource: 'Personal', status: 'Failed', attempts: 3, sentAt: null },
        { id: 2, studentId: 1, studentNumber: '220201034', firstName: 'Mehmet', lastName: 'Yılmaz', toAddress: 'mehmet@example.com',
          addressSource: 'Personal', status: 'Sent', attempts: 1, sentAt: '2026-12-07T09:00:05Z' },
      ],
    }
    mockFetch({
      ...advisorSession,
      'GET /api/emails': () => ({ status: 200, body: { items: [batch, { ...batch, id: 6, kind: 'DeadlineReminder', subject: 'Hatırlatma', failedCount: 0, sentCount: 3, studentCount: 3, addressChoice: 'School', categoryName: 'Staj defteri' }], totalCount: 2, page: 1, pageSize: 20 } }),
      'GET /api/emails/5': () => ({ status: 200, body: batchDetail }),
    })
    const u = userEvent.setup()
    renderApp('/mailler')

    expect(await screen.findByText('Danışmanlık görüşmesi')).toBeInTheDocument()
    expect(screen.getByText('Gönderilemeyen var')).toBeInTheDocument()
    expect(screen.getByText('11 gönderildi · 1 gönderilemedi')).toBeInTheDocument()
    expect(screen.getByText('Otomatik hatırlatma')).toBeInTheDocument()

    await u.click(screen.getByRole('button', { name: 'Danışmanlık görüşmesi: ayrıntı' }))
    const dialog = await screen.findByRole('dialog', { name: 'Danışmanlık görüşmesi' })
    const rows = await within(dialog).findAllByRole('row')
    expect(rows[1]).toHaveTextContent('Elif Şahin')
    expect(rows[1]).toHaveTextContent('Gönderilemedi')
    expect(rows[1]).toHaveTextContent('3 deneme')
    expect(rows[2]).toHaveTextContent('Gönderildi')
  })

  it('copies a built-in template and deletes an own one', async () => {
    const created: unknown[] = []
    const calls = mockFetch({
      ...advisorSession,
      'GET /api/email-templates': () => ({ status: 200, body: [builtIn, own] }),
      'POST /api/email-templates': ({ body }) => {
        created.push(body)
        return { status: 201, body: { ...own, id: 8, key: '8' } }
      },
      'DELETE /api/email-templates/7': () => ({ status: 204 }),
    })
    const u = userEvent.setup()
    renderApp('/mailler?sekme=sablonlar')

    expect(await screen.findByText('Hazır')).toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: 'Görüşmeye çağrı: kopyala ve düzenle' }))
    const dialog = await screen.findByRole('dialog', { name: 'Yeni şablon' })
    expect(within(dialog).getByLabelText('Şablon adı')).toHaveValue('Görüşmeye çağrı (kopya)')
    await u.click(within(dialog).getByRole('button', { name: 'Kaydet' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(created[0]).toEqual({ name: 'Görüşmeye çağrı (kopya)', subject: 'Danışmanlık görüşmesi', body: 'Merhaba {ad},\n\nGörüşelim.' })

    expect(screen.queryByRole('button', { name: 'Görüşmeye çağrı: sil' })).not.toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: 'Staj: sil' }))
    await u.click(within(await screen.findByRole('dialog', { name: 'Şablonu sil' })).getByRole('button', { name: 'Şablonu sil' }))
    await waitFor(() => expect(calls.some((c) => c.key === 'DELETE /api/email-templates/7')).toBe(true))
  })
})
