import { fireEvent, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { KvkkDocuments, MyConsent } from '../api/types'
import { mockFetch, renderApp, session, user } from '../test/utils'

const doc = (title: string) => ({ title, content: `# ${title}\n\nMetin.` })
const documents: KvkkDocuments = {
  version: '4.0',
  notice: doc('Aydınlatma Metni'),
  explicitConsent: doc('Öğrenci Açık Rıza (Onam) Metni'),
  staffConfidentiality: doc('Personel Gizlilik Taahhütnamesi'),
  cookies: doc('Çerez ve Tarayıcı Depolama Bilgilendirmesi'),
  studentItems: [
    { key: 'notice', kind: 'NoticeRead', label: 'Aydınlatma metnini okudum.' },
    { key: 'advisor-access', kind: 'AdvisorAccess', label: 'Danışmanım görebilir.' },
    { key: 'special-data', kind: 'SpecialCategoryData', label: 'Sağlık bilgilerim işlenebilir.' },
    { key: 'scholarship', kind: 'Scholarship', label: 'Burs değerlendirmesi.' },
  ],
  staffItems: [
    { key: 'notice', kind: 'NoticeRead', label: 'Aydınlatma metnini okudum.' },
    { key: 'confidentiality', kind: 'StaffConfidentiality', label: 'Gizlilik taahhüdünü kabul ediyorum.' },
  ],
}
const student = user({ id: 'u5', userName: '220201034@ogr.selcuk.edu.tr', displayName: 'Mehmet Yılmaz', roles: ['Student'], studentId: 7, advisorId: null })

describe('KVKK onayı (9.3)', () => {
  it('student must tick every item before continuing and sends the item keys', async () => {
    let sent: unknown
    mockFetch({
      'POST /api/auth/refresh': () => ({ status: 200, body: session({ ...student, kvkkConsentRequired: true }) }),
      'GET /api/kvkk/documents': () => ({ status: 200, body: documents }),
      'POST /api/kvkk/consent': ({ body }) => {
        sent = body
        return { status: 400, body: { title: 'Sistemi kullanabilmek için tüm maddeleri onaylamanız gerekiyor.', status: 400 } }
      },
    })

    renderApp('/kvkk')

    expect(await screen.findByLabelText('Açık rıza metni')).toBeInTheDocument()
    const button = screen.getByRole('button', { name: 'Onaylıyorum, devam et' })
    await userEvent.click(screen.getByLabelText('Aydınlatma metnini okudum.'))
    await userEvent.click(screen.getByLabelText('Danışmanım görebilir.'))
    await userEvent.click(screen.getByLabelText('Burs değerlendirmesi.'))
    expect(button).toBeDisabled()

    await userEvent.click(screen.getByLabelText('Sağlık bilgilerim işlenebilir.'))
    expect(button).toBeEnabled()
    await userEvent.click(button)

    expect(await screen.findByText(/tüm maddeleri onaylamanız gerekiyor/)).toBeInTheDocument()
    expect(sent).toEqual({ acceptedItems: ['notice', 'advisor-access', 'scholarship', 'special-data'] })
  })

  it('staff sees the confidentiality pledge instead of the student consent', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({ status: 200, body: session(user({ kvkkConsentRequired: true })) }),
      'GET /api/kvkk/documents': () => ({ status: 200, body: documents }),
    })

    renderApp('/kvkk')

    expect(await screen.findByLabelText('Gizlilik taahhütnamesi')).toBeInTheDocument()
    expect(screen.getByLabelText('Gizlilik taahhüdünü kabul ediyorum.')).toBeInTheDocument()
    expect(screen.queryByLabelText('Sağlık bilgilerim işlenebilir.')).not.toBeInTheDocument()
  })
})

describe('KVKK ve gizlilik sayfası (9.3)', () => {
  it('is readable without login and is linked from the login page', async () => {
    mockFetch({
      'POST /api/auth/refresh': () => ({ status: 401, body: { title: 'Oturum yok' } }),
      'GET /api/kvkk/documents': () => ({ status: 200, body: documents }),
    })

    renderApp('/giris')
    await userEvent.click(await screen.findByRole('link', { name: 'KVKK aydınlatma metni' }))

    expect(await screen.findByRole('heading', { name: 'KVKK ve gizlilik' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('tab', { name: 'Çerezler' }))
    expect(screen.getByRole('heading', { name: 'Çerez ve Tarayıcı Depolama Bilgilendirmesi' })).toBeInTheDocument()
    expect(screen.queryByText('Rıza durumum')).not.toBeInTheDocument()
  })

  it('student sees consent status and withdraws after confirming', async () => {
    let withdrawn: unknown
    const mine: MyConsent = {
      currentVersion: '4.0', isStudent: true, consentedAt: '2026-12-11T08:00:00Z', consentedVersion: '4.0',
      history: [{ kind: 'AdvisorAccess', label: 'Danışmanım görebilir.', version: '4.0', granted: true, occurredAt: '2026-12-11T08:00:00Z' }],
    }
    mockFetch({
      'POST /api/auth/refresh': () => ({ status: 200, body: session(student) }),
      'GET /api/kvkk/documents': () => ({ status: 200, body: documents }),
      'GET /api/kvkk/me': () => ({ status: 200, body: mine }),
      'POST /api/kvkk/me/withdraw': ({ body }) => {
        withdrawn = body
        return { status: 204 }
      },
      'POST /api/auth/logout': () => ({ status: 204 }),
    })

    renderApp('/kvkk-ve-gizlilik')

    expect(await screen.findByText('Onaylı')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Açık rızamı geri al' }))
    const confirm = screen.getByRole('button', { name: 'Rızamı geri al' })
    expect(confirm).toBeDisabled()
    await userEvent.click(screen.getByLabelText('Bilgilerimin silineceğini anladım.'))
    await userEvent.click(confirm)

    expect(await screen.findByText(/Açık rızanız geri alındı/)).toBeInTheDocument()
    expect(withdrawn).toEqual({ confirm: true })
  })
})
