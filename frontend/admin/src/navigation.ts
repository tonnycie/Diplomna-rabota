import { POLICIES } from './auth/AuthProvider';

/** Имената на иконките. Самите очертания са в `EtiketVMenyuto`. */
export type NavIcon = 'camera';

export interface NavItem {
  path: string;
  label: string;

  /**
   * Политиката, която отключва записа (решение 9). Панелът вече не преписва
   * кои роли какво могат: правата идват от /api/auth/permissions, където
   * важи същата проверка като [Authorize] на сървъра. Така нова роля от
   * екрана „Роли“ вижда правилните менюта без промяна тук.
   */
  policy: string;

  /**
   * Записът се СКРИВА за човек с тази политика. Единствената употреба е
   * „Моят профил“: за администратора той е дете на групата „Потребители“
   * (като в WordPress), а за всички останали — самостоятелен запис.
   */
  skritoZa?: string;

  /** Иконка вляво от името (Р185). */
  icon?: NavIcon;

  /**
   * Брой до името (задача „Блог“, 6.3): чакащите коментари. При сгъната група
   * броят на детето стои до името на групата. Нула не се показва.
   */
  broyach?: 'komentari';
  /** Подменю (Р171). Самият запис остава връзка. */
  children?: NavItem[];
}

/**
 * Навигацията на панела. Това е само видимостта; истинската забрана е на
 * сървъра, с [Authorize]. Картата роля→политика от решение 9: администратор →
 * admin; администратор+управител → catalog при каталожните екрани и orders
 * при поръчки/склад/купони; администратор+редактор → content; трите роли →
 * staff.
 */
export const NAVIGATION: NavItem[] = [
  { path: '/', label: 'Табло', policy: POLICIES.staff },
  // Блогът (задача „Блог“, решение 1): веднага под „Табло“. Само „съдържание“
  // (решение 2) — управителят не вижда групата и получава 403 от сървъра.
  {
    path: '/publikacii',
    label: 'Блог публикации',
    policy: POLICIES.content,
    children: [
      { path: '/publikacii', label: 'Всички', policy: POLICIES.content },
      { path: '/publikacii/nova', label: 'Добавяне на публикация', policy: POLICIES.content },
      { path: '/publikacii/kategorii', label: 'Категории', policy: POLICIES.content },
      { path: '/publikacii/etiketi', label: 'Етикети', policy: POLICIES.content },
      { path: '/publikacii/komentari', label: 'Коментари', policy: POLICIES.content, broyach: 'komentari' },
    ],
  },
  // Всичко, което описва продукта, е под него (Р171): категориите, свойствата,
  // етикетите и марките нямат смисъл без предмета, към който сочат.
  {
    path: '/produkti',
    label: 'Продукти',
    policy: POLICIES.staff,
    children: [
      { path: '/produkti', label: 'Всички продукти', policy: POLICIES.staff },
      // Само с право за писане в каталога: връзка, която винаги води до
      // „Няма достъп“, е по-лоша от липсваща.
      { path: '/produkti/nov', label: 'Добави нов продукт', policy: POLICIES.catalog },
      // „Служител“: редакторът чете дървото, защото статия сочи към категория.
      // Писането е под „каталог“ и екранът за промяна не е за него.
      { path: '/kategorii', label: 'Категории', policy: POLICIES.staff },
      // Четвъртата ос. „Служител“ по същата причина като дървото: редакторът
      // чете свойствата, за да опише предмет в статия, но не ги редактира.
      { path: '/atributi', label: 'Атрибути', policy: POLICIES.staff },
      // Това са таговете (Р171). „Етикети“ в изискванията значи и значките
      // „Нов/Промо/Хит“ от Етап 18, а те са друго нещо.
      { path: '/tagove', label: 'Етикети', policy: POLICIES.staff },
      { path: '/marki', label: 'Марки', policy: POLICIES.staff },
      // Бъндълите „Често купувани заедно“ (Р218). Екран за писане — под
      // „каталог“, както „Добави нов продукт“.
      {
        path: '/chesto-kupuvani',
        label: 'Често купувани заедно',
        policy: POLICIES.catalog,
        children: [
          { path: '/chesto-kupuvani', label: 'Всички', policy: POLICIES.catalog },
          { path: '/chesto-kupuvani/nov', label: 'Добави нов', policy: POLICIES.catalog },
        ],
      },
      // Общият изглед на фидовете и импортите (задача „Експорт/импорт“,
      // решение 14). Всичко по експорта е под „каталог“.
      { path: '/eksporti', label: 'Експорти', policy: POLICIES.catalog },
      // Заглушка до Етап 16 (виж App.tsx). Отзивите са продуктови — „каталог“.
      { path: '/otzivi', label: 'Отзиви', policy: POLICIES.catalog },
    ],
  },
  // Политиката на сървъра е „служител“ — обединението на „каталог“ и
  // „съдържание“: снимки искат и продуктът, и блогът.
  //
  // Адресите остават `/mediya…`, както „Етикети“ остана на `/tagove` (Р185).
  {
    path: '/mediya',
    label: 'Файлове',
    icon: 'camera',
    policy: POLICIES.staff,
    children: [
      { path: '/mediya/dobavi', label: 'Добави снимка', policy: POLICIES.staff },
      { path: '/mediya', label: 'Библиотека', policy: POLICIES.staff },
    ],
  },
  { path: '/porachki', label: 'Поръчки', policy: POLICIES.orders },

  // Складът е свой вход, не таб на продуктите (Етап 13): наличността се
  // гледа по вариант и през целия магазин наведнъж. Бройките решават какво
  // се продава — „поръчки“.
  { path: '/sklad', label: 'Склад', policy: POLICIES.orders },

  // Купоните са търговски инструмент (Етап 12): управителят пуска кампания,
  // без да чака администратора — „поръчки“.
  { path: '/kuponi', label: 'Купони', policy: POLICIES.orders },

  // Писмата на магазина: кое писмо тръгва е търговско решение — „поръчки“,
  // както купоните.
  {
    path: '/marketing/imeyli',
    label: 'Маркетинг',
    policy: POLICIES.orders,
    children: [
      { path: '/marketing/imeyli', label: 'Имейли', policy: POLICIES.orders },
    ],
  },

  // „Анализи“ заменя планираната страница „Отчети“ (Р254). Числата са
  // търговски — „поръчки“, както на сървъра (Р261). Седем страници имат
  // съдържание; „Наличност“ е заглушка. „Печалба“ е с доставните цени —
  // затова и тя е само с политика `Orders` (Р330).
  {
    path: '/analizi/produkti',
    label: 'Анализи',
    policy: POLICIES.orders,
    children: [
      { path: '/analizi/produkti', label: 'Продукти', policy: POLICIES.orders },
      { path: '/analizi/prihodi', label: 'Приходи', policy: POLICIES.orders },
      { path: '/analizi/pechalba', label: 'Печалба', policy: POLICIES.orders },
      { path: '/analizi/porachki', label: 'Поръчки', policy: POLICIES.orders },
      { path: '/analizi/variacii', label: 'Вариации', policy: POLICIES.orders },
      { path: '/analizi/kategorii', label: 'Категории', policy: POLICIES.orders },
      { path: '/analizi/kodove', label: 'Кодове за отстъпка', policy: POLICIES.orders },
      { path: '/analizi/nalichnost', label: 'Наличност', policy: POLICIES.orders },
    ],
  },

  { path: '/klienti', label: 'Клиенти', policy: POLICIES.orders },

  // Групата „Потребители“ (решение 1): като в WordPress — всички профили,
  // добавянето, ролите и собственият профил на едно място.
  {
    path: '/potrebiteli',
    label: 'Потребители',
    policy: POLICIES.admin,
    children: [
      { path: '/potrebiteli', label: 'Всички', policy: POLICIES.admin },
      { path: '/potrebiteli/nov', label: 'Добавяне на потребител', policy: POLICIES.admin },
      { path: '/potrebiteli/roli', label: 'Роли', policy: POLICIES.admin },
      { path: '/profil', label: 'Моят профил', policy: POLICIES.staff },
    ],
  },

  // Същият запис за всички без администраторската политика: те не виждат
  // групата „Потребители“, а собственият профил им трябва (решение 1).
  {
    path: '/profil',
    label: 'Моят профил',
    policy: POLICIES.staff,
    skritoZa: POLICIES.admin,
  },

  { path: '/dnevnik', label: 'Дневник', policy: POLICIES.admin },
  { path: '/nastroyki', label: 'Настройки', policy: POLICIES.admin },
];
