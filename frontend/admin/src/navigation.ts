import { ROLES } from './auth/AuthProvider';

/** Имената на иконките. Самите очертания са в `EtiketVMenyuto`. */
export type NavIcon = 'camera';

export interface NavItem {
  path: string;
  label: string;
  roles: string[];
  /** Иконка вляво от името (Р185). */
  icon?: NavIcon;
  /** Подменю (Р171). Самият запис остава връзка. */
  children?: NavItem[];
}

/**
 * Навигацията на панела. Всеки вход носи ролите, за които има смисъл —
 * редакторът не вижда поръчки, управителят не вижда настройките на сайта.
 * Това е само видимостта; истинската забрана е на сървъра, с [Authorize].
 */
export const NAVIGATION: NavItem[] = [
  { path: '/', label: 'Табло', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
  // Всичко, което описва продукта, е под него (Р171): категориите, свойствата,
  // етикетите и марките нямат смисъл без предмета, към който сочат.
  {
    path: '/produkti',
    label: 'Продукти',
    roles: [ROLES.administrator, ROLES.manager, ROLES.editor],
    children: [
      { path: '/produkti', label: 'Всички продукти', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
      // Без редактора, както е и маршрутът: връзка, която винаги води до
      // „Няма достъп“, е по-лоша от липсваща.
      { path: '/produkti/nov', label: 'Добави нов продукт', roles: [ROLES.administrator, ROLES.manager] },
      // Трите роли: редакторът чете дървото, защото статия сочи към категория.
      // Писането е под политика „каталог“ и екранът за промяна не е за него.
      { path: '/kategorii', label: 'Категории', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
      // Четвъртата ос. Трите роли по същата причина като дървото: редакторът чете
      // свойствата, за да опише предмет в статия, но не ги редактира.
      { path: '/atributi', label: 'Атрибути', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
      // Това са таговете (Р171). „Етикети“ в изискванията значи и значките
      // „Нов/Промо/Хит“ от Етап 18, а те са друго нещо.
      { path: '/tagove', label: 'Етикети', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
      { path: '/marki', label: 'Марки', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
      // Бъндълите „Често купувани заедно“ (Р218). Без редактора, както при
      // „Добави нов продукт“: връзка към екран, който винаги отказва писане,
      // е по-лоша от липсваща. Група в групата: „Всички“ дели адреса на
      // родителя си, както „Всички продукти“ дели „/produkti“.
      {
        path: '/chesto-kupuvani',
        label: 'Често купувани заедно',
        roles: [ROLES.administrator, ROLES.manager],
        children: [
          { path: '/chesto-kupuvani', label: 'Всички', roles: [ROLES.administrator, ROLES.manager] },
          { path: '/chesto-kupuvani/nov', label: 'Добави нов', roles: [ROLES.administrator, ROLES.manager] },
        ],
      },
      // Общият изглед на фидовете и импортите (задача „Експорт/импорт“,
      // решение 14). Без редактора: всичко по експорта е под „каталог“.
      { path: '/eksporti', label: 'Експорти', roles: [ROLES.administrator, ROLES.manager] },
      // Заглушка до Етап 16 (виж App.tsx).
      { path: '/otzivi', label: 'Отзиви', roles: [ROLES.administrator, ROLES.manager] },
    ],
  },
  // Политиката на сървъра е „служител“ — обединението на „каталог“ и
  // „съдържание“. Трите роли, защото снимки искат и продуктът, и блогът.
  //
  // Адресите остават `/mediya…`, както „Етикети“ остана на `/tagove` (Р185).
  {
    path: '/mediya',
    label: 'Файлове',
    icon: 'camera',
    roles: [ROLES.administrator, ROLES.manager, ROLES.editor],
    children: [
      { path: '/mediya/dobavi', label: 'Добави снимка', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
      { path: '/mediya', label: 'Библиотека', roles: [ROLES.administrator, ROLES.manager, ROLES.editor] },
    ],
  },
  { path: '/porachki', label: 'Поръчки', roles: [ROLES.administrator, ROLES.manager] },

  // Складът е свой вход, не таб на продуктите (Етап 13): наличността се
  // гледа по вариант и през целия магазин наведнъж — „кои бройки свършват“ е
  // въпрос на сутринта, а не нещо, което се търси продукт по продукт.
  // Политиката на сървъра е „поръчки“: бройките решават какво се продава.
  { path: '/sklad', label: 'Склад', roles: [ROLES.administrator, ROLES.manager] },

  // Купоните са под „поръчки“ по роля, не под „настройки“ (Етап 12): купонът
  // е търговски инструмент и управителят трябва да може да пусне кампания,
  // без да чака администратора. Методите на доставка остават при
  // администратора, защото те важат за всяка поръчка.
  { path: '/kuponi', label: 'Купони', roles: [ROLES.administrator, ROLES.manager] },

  // Писмата на магазина (решение 11). Администратор + управител, както
  // купоните: кое писмо тръгва е търговско решение. Самият запис води към
  // „Имейли“ — друго дете групата още няма.
  {
    path: '/marketing/imeyli',
    label: 'Маркетинг',
    roles: [ROLES.administrator, ROLES.manager],
    children: [
      { path: '/marketing/imeyli', label: 'Имейли', roles: [ROLES.administrator, ROLES.manager] },
    ],
  },

  { path: '/klienti', label: 'Клиенти', roles: [ROLES.administrator, ROLES.manager] },
  { path: '/sadarzhanie', label: 'Съдържание', roles: [ROLES.administrator, ROLES.editor] },
  { path: '/potrebiteli', label: 'Потребители', roles: [ROLES.administrator] },
  { path: '/dnevnik', label: 'Дневник', roles: [ROLES.administrator] },
  { path: '/nastroyki', label: 'Настройки', roles: [ROLES.administrator] },
];