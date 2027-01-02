import { api } from './client';
import type { PagedResult } from './client';

/** Ред от дневника, както идва от `/api/audit` и от детайла на потребител. */
export interface AuditEntry {
  id: string;
  occurredAt: string;
  userId: string | null;
  userEmail: string;
  action: string;
  entityType: string | null;
  entityId: string | null;
  changes: string | null;
  ip: string | null;
}

/**
 * Кодовете на действията на български. Дневникът пази кода, защото кодът не
 * се мени и по него се филтрира; текстът е само за четене и живее тук.
 * Непознат код се показва както е — по-добре „user.archived“ на екрана,
 * отколкото празен ред, който изглежда като счупен запис.
 */
const DEYSTVIYA: Record<string, string> = {
  'auth.login': 'Влизане',
  'auth.login_failed': 'Неуспешно влизане',
  'auth.login_blocked': 'Опит в заключен профил',
  'auth.login_inactive': 'Опит в изключен профил',
  'auth.logout': 'Излизане',
  'auth.token_reused': 'Повторно използван токен',
  'auth.password_changed': 'Сменена парола',
  'auth.password_change_failed': 'Неуспешна смяна на парола',
  'auth.password_reset_requested': 'Заявена нова парола',
  'auth.password_reset': 'Нулирана парола',
  'auth.password_reset_failed': 'Неуспешно нулиране',
  'user.created': 'Създаден профил',
  'user.updated': 'Променен профил',
  'user.deleted': 'Изтрит профил',
  'user.role_changed': 'Сменена роля',
  'user.sessions_revoked': 'Отменени сесии',
  'user.invited': 'Изпратена покана',
  'user.invite_accepted': 'Приета покана',
  'user.invite_failed': 'Неуспешна покана',

  // Задача „Експорт/импорт“.
  'product.exported': 'Експорт на продукти',
  'product.imported': 'Импорт на продукти',
  'feed.generated': 'Генериран фид (ръчно)',
  'feed.created': 'Създаден фид',
  'feed.updated': 'Променен фид',
  'feed.deleted': 'Изтрит фид',
  'export_profile.created': 'Създаден експортен профил',
  'export_profile.updated': 'Променен експортен профил',
  'export_profile.deleted': 'Изтрит експортен профил',

  // Задача „Анализи → Приходи“ (Р271).
  'report.exported': 'Изтеглена справка',

  // Задача „Блог“: публикациите и термините минават през автоматичния запис,
  // коментарите — само изрично, без текста и без името (6.1).
  'blog_post.created': 'Създадена публикация',
  'blog_post.updated': 'Променена публикация',
  'blog_post.deleted': 'Изтрита публикация',
  'blog_category.created': 'Създадена категория на блога',
  'blog_category.updated': 'Променена категория на блога',
  'blog_category.deleted': 'Изтрита категория на блога',
  'blog_tag.created': 'Създаден етикет на блога',
  'blog_tag.updated': 'Променен етикет на блога',
  'blog_tag.deleted': 'Изтрит етикет на блога',
  'blog_comment.status_changed': 'Сменено състояние на коментар',
  'blog_comment.replied': 'Отговор на коментар',
  'blog_comment.deleted': 'Изтрит коментар',
};

export function opishiDeystvie(action: string): string {
  return DEYSTVIYA[action] ?? action;
}

const KRATKA_DATA = new Intl.DateTimeFormat('bg-BG', {
  day: 'numeric',
  month: 'short',
  hour: '2-digit',
  minute: '2-digit',
});

const PALNA_DATA = new Intl.DateTimeFormat('bg-BG', {
  dateStyle: 'medium',
  timeStyle: 'short',
});

const SAMO_DEN = new Intl.DateTimeFormat('bg-BG', { dateStyle: 'medium' });

export function kogaKratko(kogato: string): string {
  return KRATKA_DATA.format(new Date(kogato));
}

export function kogaPalno(kogato: string | null): string {
  return kogato ? PALNA_DATA.format(new Date(kogato)) : '—';
}

/** Денят без час: за колона, в която часът само разширява таблицата. */
export function kogaDen(kogato: string): string {
  return SAMO_DEN.format(new Date(kogato));
}

const CHASTI_NA_DATA = new Intl.DateTimeFormat('bg-BG', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});

/**
 * „26.12.2026 в 10:21“. Сглобява се от частите: `bg-BG` сам слага „г.“ след
 * годината, а в изречение „на 26.12.2026 г., 10:21“ се чете тежко.
 */
export function kogaVIzrechenie(kogato: string): string {
  const chasti = CHASTI_NA_DATA.formatToParts(new Date(kogato));

  function chast(vid: Intl.DateTimeFormatPartTypes): string {
    return chasti.find((edna) => edna.type === vid)?.value ?? '';
  }

  return `${chast('day')}.${chast('month')}.${chast('year')} в ${chast('hour')}:${chast('minute')}`;
}

export interface DnevnikFiltri {
  /** Търси в имейла на изпълнителя. */
  search: string;
  action: string;
  page: number;
  pageSize: number;
}

export function tarsiDnevnik(filtri: DnevnikFiltri): Promise<PagedResult<AuditEntry>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.action) {
    zapitvane.set('action', filtri.action);
  }

  return api.get<PagedResult<AuditEntry>>(`/api/audit?${zapitvane}`);
}

/**
 * Действията за падащия филтър. Вземат се от същата таблица, с която се
 * превеждат — филтър, който показва действие, липсващо в превода, значи
 * някъде има код без име.
 */
export const DEYSTVIYA_ZA_FILTAR: { kod: string; tekst: string }[] = Object.entries(
  DEYSTVIYA,
).map(([kod, tekst]) => ({ kod, tekst }));
