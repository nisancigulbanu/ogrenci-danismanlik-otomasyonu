import { useMutation, useQuery } from '@tanstack/react-query'
import { StyleSheet, View } from 'react-native'
import { authApi } from '../api/auth'
import { ApiError, NetworkError } from '../api/client'
import { Guard } from '../auth/Guard'
import { paths } from '../auth/paths'
import { AccountSetup } from '../components/AccountSetup'
import { Alert, AppText, Button, Loading } from '../components/ui'
import { markdownBlocks } from '../lib/markdown'
import { colors, fontSizes, radii, spacing } from '../theme'

/**
 * KVKK aydınlatma metni ve onayı (ilk girişte ya da metin sürümü değiştiğinde). Onaydan sonra sunucu yeni token döner;
 * yeni refresh token güvenli depoya yazılır, yönlendirmeyi Guard yapar.
 */
export default function KvkkScreen() {
  return (
    <Guard path={paths.kvkk}>
      <KvkkConsent />
    </Guard>
  )
}

function KvkkConsent() {
  const notice = useQuery({ queryKey: ['kvkk-notice'], queryFn: authApi.getKvkkNotice })
  const consent = useMutation({ mutationFn: authApi.acceptKvkk })

  return (
    <AccountSetup step={2} title="Kişisel verilerin korunması">
      <AppText style={{ color: colors.textSecondary }}>
        Sistemi kullanmaya başlamadan önce aşağıdaki aydınlatma metnini okuyup onaylamanız gerekiyor.
      </AppText>

      {notice.isPending ? <Loading label="Metin yükleniyor" /> : null}
      {notice.isError ? <Alert>Aydınlatma metni yüklenemedi. Bağlantınızı kontrol edip tekrar deneyin.</Alert> : null}
      {notice.data ? (
        <View style={styles.notice} accessibilityLabel="Aydınlatma metni">
          {markdownBlocks(notice.data.content).map((block, i) => (
            <AppText
              key={i}
              weight={block.kind === 'heading' ? 'semibold' : 'regular'}
              accessibilityRole={block.kind === 'heading' ? 'header' : undefined}
              style={block.kind === 'heading' ? styles.heading : block.kind === 'quote' ? styles.quote : styles.paragraph}
            >
              {block.kind === 'bullet' ? `•  ${block.text}` : block.text}
            </AppText>
          ))}
          <AppText style={styles.version}>Metin sürümü {notice.data.version}</AppText>
        </View>
      ) : null}

      {consent.isError ? (
        <Alert>
          {consent.error instanceof ApiError || consent.error instanceof NetworkError
            ? consent.error.message
            : 'Onay kaydedilemedi. Lütfen tekrar deneyin.'}
        </Alert>
      ) : null}

      <Button title="Okudum, onaylıyorum" onPress={() => consent.mutate()} loading={consent.isPending} disabled={!notice.data} />
    </AccountSetup>
  )
}

const styles = StyleSheet.create({
  notice: {
    gap: spacing.sm,
    padding: spacing.md,
    borderRadius: radii.md,
    backgroundColor: colors.surfaceObs,
  },
  heading: { fontSize: fontSizes.lg, marginTop: spacing.xs },
  paragraph: { fontSize: fontSizes.md, color: colors.textSecondary, lineHeight: 21 },
  // Web'deki blockquote ile aynı: turuncu zemin = dikkat
  quote: {
    fontSize: fontSizes.md,
    lineHeight: 21,
    color: colors.warning,
    backgroundColor: colors.warningSoft,
    borderRadius: radii.md,
    paddingVertical: 10,
    paddingHorizontal: 14,
    overflow: 'hidden',
  },
  version: { fontSize: fontSizes.xs, color: colors.textMuted },
})
