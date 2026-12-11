import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { authApi } from '../api/auth'
import { ApiError } from '../api/client'
import type { KvkkDocument } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Alert } from '../components/Alert'
import { Button } from '../components/Button'
import { Checkbox } from '../components/Checkbox'
import { SimpleMarkdown } from '../components/SimpleMarkdown'
import { Spinner } from '../components/Spinner'
import { AccountSetupLayout } from './AccountSetupLayout'
import styles from './KvkkConsentPage.module.css'

/**
 * KVKK onayı (ilk girişte ya da metin sürümü değiştiğinde, 9.3). Öğrenci aydınlatma metnini okur ve açık rıza
 * maddelerini, personel gizlilik taahhüdünü tek tek işaretler. Tüm maddeler işaretlenmeden devam edilemez
 * (sunucu da zorlar). Onaydan sonra oturum yenilenir; yönlendirmeyi RequireAuth yapar.
 */
export function KvkkConsentPage() {
  const { user } = useAuth()
  const isStudent = user?.roles.includes('Student') ?? false
  const documents = useQuery({ queryKey: ['kvkk-documents'], queryFn: authApi.getKvkkDocuments })
  const consent = useMutation({ mutationFn: authApi.acceptKvkk })
  const [checked, setChecked] = useState<Set<string>>(new Set())

  const docs = documents.data
  const items = docs ? (isStudent ? docs.studentItems : docs.staffItems) : []
  const allChecked = items.length > 0 && items.every((i) => checked.has(i.key))
  const toggle = (key: string, on: boolean) =>
    setChecked((prev) => {
      const next = new Set(prev)
      if (on) next.add(key)
      else next.delete(key)
      return next
    })

  return (
    <AccountSetupLayout title="Kişisel verilerin korunması">
      <p>
        {isStudent
          ? 'Danışmanınız bilgilerinizi görebilmeden önce aşağıdaki metinleri okuyup her maddeyi ayrı ayrı onaylamanız gerekiyor.'
          : 'Öğrenci verilerine erişmeden önce aydınlatma metnini okuyup gizlilik taahhüdünü onaylamanız gerekiyor.'}
      </p>

      {documents.isPending ? <Spinner label="Metinler yükleniyor" /> : null}
      {documents.isError ? <Alert>Metinler yüklenemedi. Sayfayı yenileyip tekrar deneyin.</Alert> : null}
      {docs ? (
        <>
          <DocumentBox document={docs.notice} label="Aydınlatma metni" />
          <details className={styles.more}>
            <summary>{docs.cookies.title}</summary>
            <SimpleMarkdown source={docs.cookies.content} />
          </details>
          <DocumentBox
            document={isStudent ? docs.explicitConsent : docs.staffConfidentiality}
            label={isStudent ? 'Açık rıza metni' : 'Gizlilik taahhütnamesi'}
          />
          <p className={styles.version}>
            Metin sürümü {docs.version} ·{' '}
            <Link to="/kvkk-ve-gizlilik" target="_blank">
              Metinleri ayrı sayfada aç
            </Link>
          </p>

          <fieldset className={styles.items}>
            <legend>Onay maddeleri</legend>
            {items.map((item) => (
              <Checkbox
                key={item.key}
                label={item.label}
                checked={checked.has(item.key)}
                onChange={(e) => toggle(item.key, e.target.checked)}
              />
            ))}
          </fieldset>
        </>
      ) : null}

      {consent.isError ? (
        <Alert>{consent.error instanceof ApiError ? consent.error.message : 'Onay kaydedilemedi. Lütfen tekrar deneyin.'}</Alert>
      ) : null}

      <Button onClick={() => consent.mutate([...checked])} loading={consent.isPending} disabled={!allChecked}>
        Onaylıyorum, devam et
      </Button>
      <p className={styles.hint}>
        Sistemi kullanabilmek için tüm maddeleri onaylamanız gerekir. Onay vermek istemiyorsanız sağ üstten çıkış
        yapabilirsiniz; danışmanlık hizmetini yüz yüze almaya devam edersiniz.
        {isStudent ? ' Rızanızı daha sonra "KVKK ve gizlilik" sayfasından geri alabilirsiniz.' : ''}
      </p>
    </AccountSetupLayout>
  )
}

function DocumentBox({ document, label }: { document: KvkkDocument; label: string }) {
  return (
    <div className={styles.notice} tabIndex={0} aria-label={label}>
      <SimpleMarkdown source={document.content} />
    </div>
  )
}
