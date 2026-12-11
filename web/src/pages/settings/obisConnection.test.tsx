import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ObisConnection } from '../../api/types'
import { mockFetch, renderApp, session, user } from '../../test/utils'

const head = user({ id: 'u2', userName: 'fsari', displayName: 'Furkan Sarı', roles: ['DepartmentAdmin'], advisorId: 2, departmentId: 1 })
const sysAdmin = user({ id: 'u9', userName: 'sistem.admin', displayName: 'Sistem Yöneticisi', roles: ['SystemAdmin'], advisorId: null })
const asUser = (u: ReturnType<typeof user>) => ({ 'POST /api/auth/refresh': () => ({ status: 200, body: session(u) }) })

function connection(overrides: Partial<ObisConnection> = {}): ObisConnection {
  return {
    baseUrl: 'https://tf.selcuk.edu.tr/testapi',
    hasApiKey: false,
    departmentCodes: ['033001'],
    requestDelayMilliseconds: 300,
    timeoutSeconds: 30,
    origin: 'File',
    updatedAt: null,
    updatedByName: null,
    allowedHosts: ['tf.selcuk.edu.tr'],
    dataSource: 'Http',
    devSourceLabel: null,
    ...overrides,
  }
}

describe('OBİS bağlantısı (9.2)', () => {
  it('is in the menu of the department head and saves the new address', async () => {
    let sent: unknown
    mockFetch({
      ...asUser(head),
      'GET /api/settings/obis-connection': () => ({ status: 200, body: connection() }),
      'PUT /api/settings/obis-connection': ({ body }) => {
        sent = body
        return { status: 200, body: connection({ baseUrl: 'https://tf.selcuk.edu.tr/api', origin: 'Panel', updatedAt: '2026-12-11T09:00:00Z', updatedByName: 'Prof. Dr. Furkan Sarı', departmentCodes: ['033001', '033002'] }) }
      },
    })

    renderApp('/obis-baglantisi')

    expect(await screen.findByRole('heading', { name: 'OBİS bağlantısı' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'OBİS bağlantısı' })).toHaveAttribute('href', '/obis-baglantisi')
    expect(await screen.findByText(/ayar dosyasındaki değerler geçerli/)).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Servis adresi'), { target: { value: 'https://tf.selcuk.edu.tr/api' } })
    fireEvent.change(screen.getByLabelText('Birim kodları'), { target: { value: '033001, 33002' } })
    fireEvent.click(screen.getByRole('button', { name: 'Kaydet' }))

    expect(await screen.findByText(/Bağlantı ayarları kaydedildi/)).toBeInTheDocument()
    expect(sent).toEqual({
      baseUrl: 'https://tf.selcuk.edu.tr/api', apiKey: null, removeApiKey: false, departmentCodes: ['033001', '33002'],
      requestDelayMilliseconds: 300, timeoutSeconds: 30,
    })
    expect(screen.getByText(/Prof\. Dr\. Furkan Sarı/)).toBeInTheDocument()
  })

  it('shows the server field error for an address outside the allowed hosts', async () => {
    mockFetch({
      ...asUser(sysAdmin),
      'GET /api/settings/obis-connection': () => ({ status: 200, body: connection() }),
      'PUT /api/settings/obis-connection': () => ({
        status: 400,
        body: { title: 'Bağlantı ayarları kaydedilemedi; işaretli alanları düzeltin.', status: 400, errors: { baseUrl: 'kotu.example.com izinli sunucular arasında değil.' } },
      }),
    })

    renderApp('/obis-baglantisi')

    fireEvent.change(await screen.findByLabelText('Servis adresi'), { target: { value: 'https://kotu.example.com/api' } })
    fireEvent.click(screen.getByRole('button', { name: 'Kaydet' }))

    expect(await screen.findByText('kotu.example.com izinli sunucular arasında değil.')).toBeInTheDocument()
  })

  it('tests the connection and shows the service version', async () => {
    mockFetch({
      ...asUser(head),
      'GET /api/settings/obis-connection': () => ({ status: 200, body: connection({ hasApiKey: true }) }),
      'POST /api/settings/obis-connection/test': () => ({
        status: 200,
        body: { succeeded: true, message: 'Bağlantı kuruldu; servis durumu: calisiyor.', serviceVersion: '2.1.0', counts: { ogrenci: 50 }, elapsedMilliseconds: 120 },
      }),
    })

    renderApp('/obis-baglantisi')

    expect(await screen.findByText(/Kayıtlı bir anahtar var/)).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Bağlantıyı sına' }))
    expect(await screen.findByText(/Sürüm 2\.1\.0/)).toBeInTheDocument()
    expect(screen.getByText(/ogrenci 50/)).toBeInTheDocument()
  })
})
