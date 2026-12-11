import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { authApi } from '../api/auth'
import { ApiError } from '../api/client'
import { kvkkApi } from '../api/kvkk'
import type { KvkkDocuments } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Alert } from '../components/Alert'
import { Badge } from '../components/Badge'
import { Button } from '../components/Button'
import { Checkbox } from '../components/Checkbox'
import { Dialog } from '../components/Dialog'
import { Logo } from '../components/Logo'
import { SimpleMarkdown } from '../components/SimpleMarkdown'
import { Spinner } from '../components/Spinner'
import { ThemeToggle } from '../components/ThemeToggle'
import { saveBlob } from '../lib/documents'
import { formatDateTimeWithYear } from '../lib/format'
import layout from './AccountSetupLayout.module.css'
import styles from './KvkkPrivacyPage.module.css'

type Tab = 'notice' | 'consent' | 'staff' | 'cookies'

const tabs: { key: Tab; label: string }[] = [
  { key: 'notice', label: 'Aydınlatma metni' },
  { key: 'consent', label: 'Öğrenci açık rıza metni' },
  { key: 'staff', label: 'Personel gizlilik taahhüdü' },
  { key: 'cookies', label: 'Çerezler' },
]

/**
 * "KVKK ve gizlilik" sayfası (9.3): giriş yapmadan da açılır (giriş sayfası ve menüdeki bağlantı). Giriş yapmış ve
 * onay vermiş kullanıcı burada rıza durumunu ve geçmişini görür, onam formunu PDF olarak indirir; öğrenci rızasını
 * geri alabilir. KVKK m. 11 hakları aydınlatma metnindedir.
 */
export function KvkkPrivacyPage() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const documents = useQuery({ queryKey: ['kvkk-documents'], queryFn: authApi.getKvkkDocuments })
  const [tab, setTab] = useState<Tab>('notice')
  const signedIn = user !== null && !user.kvkkConsentRequired

  return (
    <div className={layout.page}>
      <header className={layout.header}>
        <Logo title="Öğrenci Danışmanlık Sistemi" />
        <div className={layout.headerActions}>
          <ThemeToggle onDark />
          <Link className={layout.logout} to={user ? '/' : '/giris'}>
            {user ? 'Uygulamaya dön' : 'Giriş sayfası'}
          </Link>
        </div>
      </header>
      <main className={layout.main}>
        <div className={`${layout.card} ${styles.card}`}>
          <h1 className={layout.title}>KVKK ve gizlilik</h1>

          {signedIn ? (
            <MyConsentSection
              onWithdrawn={async () => {
                // Sunucu tüm oturumları kapattı; yerel oturum da temizlenir. Bu sayfa giriş gerektirmediği için
                // yönlendirme burada (oturum kapanınca kaybolan bölümde değil) yapılır.
                await logout().catch(() => undefined)
                navigate('/giris', {
                  replace: true,
                  state: { notice: 'Açık rızanız geri alındı; bilgi formunuz, burs bilgileriniz ve fotoğrafınız silindi.' },
                })
              }}
            />
          ) : null}

          {documents.isPending ? <Spinner label="Metinler yükleniyor" /> : null}
          {documents.isError ? <Alert>Metinler yüklenemedi. Sayfayı yenileyip tekrar deneyin.</Alert> : null}
          {documents.data ? (
            <section aria-label="Metinler">
              <div className={styles.tabs} role="tablist">
                {tabs.map((t) => (
                  <button
                    key={t.key}
                    type="button"
                    role="tab"
                    aria-selected={tab === t.key}
                    className={tab === t.key ? styles.activeTab : styles.tab}
                    onClick={() => setTab(t.key)}
                  >
                    {t.label}
                  </button>
                ))}
              </div>
              <div className={styles.document} role="tabpanel">
                <SimpleMarkdown source={documentFor(documents.data, tab)} />
              </div>
              <p className={styles.muted}>Metin sürümü {documents.data.version}</p>
            </section>
          ) : null}
        </div>
      </main>
    </div>
  )
}

function documentFor(docs: KvkkDocuments, tab: Tab): string {
  switch (tab) {
    case 'notice':
      return docs.notice.content
    case 'consent':
      return docs.explicitConsent.content
    case 'staff':
      return docs.staffConfidentiality.content
    case 'cookies':
      return docs.cookies.content
  }
}

function MyConsentSection({ onWithdrawn }: { onWithdrawn: () => Promise<void> }) {
  const mine = useQuery({ queryKey: ['kvkk-me'], queryFn: kvkkApi.getMine })
  const [download, setDownload] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [understood, setUnderstood] = useState(false)
  const withdraw = useMutation({
    mutationFn: kvkkApi.withdraw,
    onSuccess: onWithdrawn,
  })

  const handlePdf = async () => {
    setDownload(null)
    try {
      const blob = await kvkkApi.downloadPdf()
      saveBlob(blob, mine.data?.isStudent ? 'kvkk-onam-formu.pdf' : 'kvkk-gizlilik-taahhudu.pdf')
    } catch (error) {
      setDownload(error instanceof ApiError ? error.message : 'PDF indirilemedi.')
    }
  }

  if (mine.isPending) return <Spinner label="Rıza durumu yükleniyor" />
  if (mine.isError || !mine.data) return <Alert>Rıza durumunuz yüklenemedi.</Alert>
  const data = mine.data
  const current = data.consentedVersion === data.currentVersion

  return (
    <section className={styles.status} aria-labelledby="my-consent-title">
      <h2 id="my-consent-title" className={styles.sectionTitle}>
        {data.isStudent ? 'Rıza durumum' : 'Taahhüt durumum'}
      </h2>
      <p>
        <Badge tone={current ? 'success' : 'warning'}>{current ? 'Onaylı' : 'Onay bekleniyor'}</Badge>{' '}
        {data.consentedAt ? `${formatDateTimeWithYear(data.consentedAt)} · sürüm ${data.consentedVersion}` : null}
      </p>

      {data.history.length > 0 ? (
        <details>
          <summary>Onay geçmişi ({data.history.length} kayıt)</summary>
          <ul className={styles.history}>
            {data.history.map((h, i) => (
              <li key={i}>
                <strong>{h.granted ? 'Onaylandı' : 'Geri alındı'}</strong> · {formatDateTimeWithYear(h.occurredAt)} · sürüm{' '}
                {h.version}
                <div className={styles.muted}>{h.label}</div>
              </li>
            ))}
          </ul>
        </details>
      ) : null}

      <div className={styles.actions}>
        <Button variant="secondary" onClick={() => void handlePdf()}>
          {data.isStudent ? 'Onam formunu indir (PDF)' : 'Taahhüdü indir (PDF)'}
        </Button>
        {data.isStudent ? (
          <Button variant="secondary" onClick={() => setConfirming(true)}>
            Açık rızamı geri al
          </Button>
        ) : null}
      </div>
      {download ? <Alert>{download}</Alert> : null}
      <p className={styles.muted}>
        Bilgilerinize erişme, düzeltme ve silinmesini isteme haklarınız (KVKK m. 11) için aydınlatma metnindeki başvuru
        yolunu kullanabilirsiniz. Başvurular en geç 30 gün içinde yanıtlanır.
      </p>

      {confirming ? (
        <Dialog title="Açık rızamı geri al" size="small" onClose={() => setConfirming(false)}>
          <div className={styles.dialog}>
            <Alert>
              Bilgi formunuz, burs bilgileriniz ve fotoğrafınız hemen ve geri dönüşsüz silinir; oturumunuz kapanır. Sistemi
              yeniden kullanmak için rızanızı yeniden vermeniz gerekir. OBİS'ten gelen bilgileriniz ve danışmanlık kayıtlarınız
              (görüşme notları, randevular, belgeler) kanuni yükümlülük gereği saklanmaya devam eder.
            </Alert>
            <Checkbox
              label="Bilgilerimin silineceğini anladım."
              checked={understood}
              onChange={(e) => setUnderstood(e.target.checked)}
            />
            {withdraw.isError ? (
              <Alert>{withdraw.error instanceof ApiError ? withdraw.error.message : 'Rıza geri alınamadı.'}</Alert>
            ) : null}
            <div className={styles.actions}>
              <Button variant="secondary" onClick={() => setConfirming(false)}>
                Vazgeç
              </Button>
              <Button onClick={() => withdraw.mutate()} disabled={!understood} loading={withdraw.isPending}>
                Rızamı geri al
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </section>
  )
}
