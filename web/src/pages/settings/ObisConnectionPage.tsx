import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { obisConnectionApi } from '../../api/obisConnection'
import type { ObisConnection, ObisConnectionTestResult } from '../../api/types'
import { Alert } from '../../components/Alert'
import { Button } from '../../components/Button'
import { Card } from '../../components/Card'
import { Checkbox } from '../../components/Checkbox'
import { PageHeader } from '../../components/PageHeader'
import { Spinner } from '../../components/Spinner'
import { TextField } from '../../components/TextField'
import { formatDateTime } from '../../lib/format'
import styles from './SettingsPage.module.css'

interface FormState {
  baseUrl: string
  apiKey: string
  removeApiKey: boolean
  departmentCodes: string
  requestDelayMilliseconds: string
  timeoutSeconds: string
}

type FieldErrors = Partial<Record<keyof FormState, string>>

function toForm(c: ObisConnection): FormState {
  return {
    baseUrl: c.baseUrl,
    apiKey: '',
    removeApiKey: false,
    departmentCodes: c.departmentCodes.join(', '),
    requestDelayMilliseconds: String(c.requestDelayMilliseconds),
    timeoutSeconds: String(c.timeoutSeconds),
  }
}

const splitCodes = (text: string) =>
  text
    .split(/[\s,;]+/)
    .map((c) => c.trim())
    .filter(Boolean)

/** Sunucudan gelen alan hataları (JSON alan adı → mesaj) forma eşlenir; asıl doğrulama sunucudadır. */
function fieldErrorsFrom(error: unknown): FieldErrors {
  return error instanceof ApiError && error.fieldErrors ? (error.fieldErrors as FieldErrors) : {}
}

/**
 * OBİS bağlantısı (9.2): canlıya geçişte servis adresi kodda gömülü kalmasın diye bölüm başkanı ve sistem yöneticisi
 * adresi, API anahtarını, birim kodlarını ve istek ayarlarını buradan değiştirir. Adres yalnızca izinli sunuculardan
 * biri olabilir (giriş şifreleri bu adrese gider). API anahtarı hiçbir zaman ekrana geri gelmez.
 */
export function ObisConnectionPage() {
  const query = useQuery({ queryKey: ['settings', 'obis-connection'], queryFn: obisConnectionApi.get })

  return (
    <>
      <PageHeader title="OBİS bağlantısı" description="Öğrenci verisinin alındığı servisin adresi ve bağlantı ayarları" />
      <div className={styles.layout}>
        {query.isError ? (
          <Alert>{query.error instanceof ApiError ? query.error.message : 'Bağlantı ayarları yüklenemedi.'}</Alert>
        ) : query.isPending ? (
          <Spinner label="Bağlantı ayarları yükleniyor" />
        ) : (
          <ObisConnectionForm connection={query.data} />
        )}
      </div>
    </>
  )
}

function ObisConnectionForm({ connection }: { connection: ObisConnection }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<FormState>(() => toForm(connection))
  const [message, setMessage] = useState<string | null>(null)
  const [testResult, setTestResult] = useState<ObisConnectionTestResult | null>(null)

  const save = useMutation({
    mutationFn: () =>
      obisConnectionApi.update({
        baseUrl: form.baseUrl.trim(),
        apiKey: form.apiKey.trim() === '' ? null : form.apiKey.trim(),
        removeApiKey: form.removeApiKey,
        departmentCodes: splitCodes(form.departmentCodes),
        requestDelayMilliseconds: Number(form.requestDelayMilliseconds),
        timeoutSeconds: Number(form.timeoutSeconds),
      }),
    onSuccess: (saved) => {
      queryClient.setQueryData(['settings', 'obis-connection'], saved)
      setForm(toForm(saved))
      setMessage('Bağlantı ayarları kaydedildi. Sonraki girişler ve senkronizasyon yeni ayarları kullanır.')
    },
  })

  const test = useMutation({
    mutationFn: () =>
      obisConnectionApi.test({
        baseUrl: form.baseUrl.trim(),
        apiKey: form.apiKey.trim() === '' ? null : form.apiKey.trim(),
        timeoutSeconds: Number(form.timeoutSeconds) || 30,
      }),
    onSuccess: setTestResult,
  })

  const errors: FieldErrors = { ...fieldErrorsFrom(save.error), ...fieldErrorsFrom(test.error) }

  const update = <K extends keyof FormState>(key: K, value: FormState[K]) => {
    setMessage(null)
    setTestResult(null)
    save.reset()
    test.reset()
    setForm((current) => ({ ...current, [key]: value }))
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate()
  }

  const generalError = [save.error, test.error].find((e) => e && !(e instanceof ApiError && e.fieldErrors))

  return (
    <>
      {connection.dataSource !== 'Http' ? (
        <Alert variant="info">
          Uygulama şu an uygulama içi sahte veriyle çalışıyor (Obis:Source = {connection.dataSource}); buradaki ayar sahte
          kaynak açıkken kullanılmaz.
        </Alert>
      ) : null}
      {connection.devSourceLabel && connection.origin === 'File' ? (
        <Alert variant="info">
          Geliştirme ortamı: değerler giriş ekranında seçili kaynaktan ({connection.devSourceLabel}) geliyor. Kaydederseniz bu
          kaynağın veritabanında panel ayarı geçerli olur.
        </Alert>
      ) : null}

      <Card title="Servis">
        <form className={styles.form} onSubmit={submit} noValidate>
          <p className={styles.muted}>
            {connection.origin === 'File'
              ? 'Panelden henüz kaydedilmedi; ayar dosyasındaki değerler geçerli.'
              : `Son değişiklik: ${formatDateTime(connection.updatedAt!)} · ${connection.updatedByName}`}
          </p>
          {generalError ? (
            <Alert>{generalError instanceof ApiError ? generalError.message : 'İşlem tamamlanamadı. Lütfen tekrar deneyin.'}</Alert>
          ) : null}
          {save.error instanceof ApiError && save.error.fieldErrors ? <Alert>{save.error.message}</Alert> : null}
          {message ? <Alert variant="info">{message}</Alert> : null}

          <TextField
            label="Servis adresi"
            inputMode="url"
            value={form.baseUrl}
            onChange={(e) => update('baseUrl', e.target.value)}
            error={errors.baseUrl}
            hint={`Örnek: https://tf.selcuk.edu.tr/api (canlı) ya da https://tf.selcuk.edu.tr/testapi (test). İzinli sunucular: ${connection.allowedHosts.join(', ') || 'tanımlı değil'}.`}
          />
          <div className={styles.fields}>
            <TextField
              label="API anahtarı"
              type="password"
              revealable
              autoComplete="off"
              value={form.apiKey}
              disabled={form.removeApiKey}
              onChange={(e) => update('apiKey', e.target.value)}
              error={errors.apiKey}
              hint={connection.hasApiKey ? 'Kayıtlı bir anahtar var; değiştirmek için yenisini yazın, boş bırakırsanız korunur.' : 'Servis anahtar istemiyorsa boş bırakın.'}
            />
            <TextField
              label="Birim kodları"
              value={form.departmentCodes}
              onChange={(e) => update('departmentCodes', e.target.value)}
              error={errors.departmentCodes}
              hint="Verisi alınacak bölümlerin 6 haneli kodları, virgülle ayırın (ör. 033001)."
            />
            <TextField
              label="İstekler arası bekleme (ms)"
              inputMode="numeric"
              value={form.requestDelayMilliseconds}
              onChange={(e) => update('requestDelayMilliseconds', e.target.value)}
              error={errors.requestDelayMilliseconds}
              hint="Okul sunucusunu yormamak için senkronizasyonda istekler arasında beklenir (0–5000)."
            />
            <TextField
              label="Zaman aşımı (sn)"
              inputMode="numeric"
              value={form.timeoutSeconds}
              onChange={(e) => update('timeoutSeconds', e.target.value)}
              error={errors.timeoutSeconds}
              hint="Servis bu süre içinde yanıt vermezse istek başarısız sayılır (5–120)."
            />
          </div>
          {connection.hasApiKey ? (
            <Checkbox
              label="Kayıtlı API anahtarını sil"
              checked={form.removeApiKey}
              onChange={(e) => update('removeApiKey', e.target.checked)}
            />
          ) : null}

          {testResult ? (
            <Alert variant={testResult.succeeded ? 'info' : 'warning'}>
              {testResult.message}
              {testResult.serviceVersion ? ` Sürüm ${testResult.serviceVersion}.` : ''}
              {testResult.counts
                ? ` Kayıtlar: ${Object.entries(testResult.counts)
                    .map(([k, v]) => `${k} ${v}`)
                    .join(', ')}.`
                : ''}{' '}
              ({testResult.elapsedMilliseconds} ms)
            </Alert>
          ) : null}

          <div className={styles.actions}>
            <Button type="button" variant="secondary" loading={test.isPending} onClick={() => test.mutate()}>
              Bağlantıyı sına
            </Button>
            <Button type="submit" loading={save.isPending}>
              Kaydet
            </Button>
          </div>
        </form>
      </Card>

      <Card title="Bilinmesi gerekenler">
        <ul className={styles.notes}>
          <li>Ayar tüm sistem içindir; kaydettiğiniz anda sonraki girişler ve OBİS senkronizasyonu yeni adresi kullanır.</li>
          <li>Kullanıcıların giriş şifreleri bu adrese doğrulanmak üzere gönderilir. Bu yüzden adres yalnızca izinli sunuculardan biri olabilir; yeni sunucu sistem yöneticisi tarafından ayar dosyasına eklenir.</li>
          <li>"Bağlantıyı sına" servise tek bir istek atar; şifre ya da öğrenci verisi göndermez.</li>
          <li>Her değişiklik işlem kayıtlarına yazılır. API anahtarı şifreli saklanır, ekranda ve kayıtlarda görünmez.</li>
        </ul>
      </Card>
    </>
  )
}
