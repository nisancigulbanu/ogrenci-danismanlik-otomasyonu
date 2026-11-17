import { useMutation, useQuery } from '@tanstack/react-query'
import { authApi } from '../api/auth'
import { ApiError } from '../api/client'
import { Alert } from '../components/Alert'
import { Button } from '../components/Button'
import { SimpleMarkdown } from '../components/SimpleMarkdown'
import { Spinner } from '../components/Spinner'
import { AccountSetupLayout } from './AccountSetupLayout'
import styles from './KvkkConsentPage.module.css'

/**
 * KVKK aydınlatma metni ve onayı (ilk girişte ya da metin sürümü değiştiğinde).
 * Onaydan sonra oturum yenilenir; yönlendirmeyi RequireAuth yapar.
 */
export function KvkkConsentPage() {
  const notice = useQuery({ queryKey: ['kvkk-notice'], queryFn: authApi.getKvkkNotice })
  const consent = useMutation({ mutationFn: authApi.acceptKvkk })

  return (
    <AccountSetupLayout step={2} title="Kişisel verilerin korunması">
      <p>Sistemi kullanmaya başlamadan önce aşağıdaki aydınlatma metnini okuyup onaylamanız gerekiyor.</p>

      {notice.isPending ? <Spinner label="Metin yükleniyor" /> : null}
      {notice.isError ? <Alert>Aydınlatma metni yüklenemedi. Sayfayı yenileyip tekrar deneyin.</Alert> : null}
      {notice.data ? (
        <>
          <div className={styles.notice} tabIndex={0} aria-label="Aydınlatma metni">
            <SimpleMarkdown source={notice.data.content} />
          </div>
          <p className={styles.version}>Metin sürümü {notice.data.version}</p>
        </>
      ) : null}

      {consent.isError ? (
        <Alert>{consent.error instanceof ApiError ? consent.error.message : 'Onay kaydedilemedi. Lütfen tekrar deneyin.'}</Alert>
      ) : null}

      <Button onClick={() => consent.mutate()} loading={consent.isPending} disabled={!notice.data}>
        Okudum, onaylıyorum
      </Button>
    </AccountSetupLayout>
  )
}
