import { useSiteSettings } from '../../api/settings';
import './Footer.css';

/* Футър — пренесен от „Футър – десктоп.html“. Текстът под логото и списъците
   са временно в кода; стават настройки и менюта в Етап 16. Телефонът и името
   идват от базата още сега. */

const CARE_LINKS = [
  { label: 'Въпроси и отговори (FAQ)', href: '/chesto-zadavani-vaprosi' },
  { label: 'Проследяване на поръчка', href: '/prosledi-porachka' },
  { label: 'Моят профил', href: '/profil' },
  { label: 'Контакти', href: '/kontakti' },
  { label: 'Блог', href: '/blog' },
  { label: 'За магазина', href: '/za-magazina' },
];

const USEFUL_LINKS = [
  { label: 'Политика за поверителност', href: '/poveritelnost' },
  { label: 'Общи условия', href: '/obshti-usloviya' },
  { label: 'Бисквитки', href: '/biskvitki' },
  { label: 'Информация за КЗП', href: '/kzp' },
  { label: 'Начини на доставка', href: '/dostavka' },
  { label: 'Информация за плащане', href: '/plashtane' },
  { label: 'Рекламации и замяна', href: '/reklamacii' },
  { label: 'Декларация за достъпност', href: '/dostapnost' },
];

const PAYMENTS = ['Visa', 'Mastercard', 'Наложен платеж'];

export function Footer() {
  const { data: settings } = useSiteSettings();
  const name = settings?.name ?? 'Перо';

  return (
    <footer className="ftr">
      <div className="ftr__wrap">
        <div className="ftr__cols">
          <div className="ftr__brand">
            <a href="/" className="ftr__logo">
              {name}.
            </a>

            <p className="ftr__about">
              Онлайн магазин за луксозни пишещи средства — модели за всеки ден и такива,
              които се подаряват веднъж.
            </p>

            {settings?.phone && (
              <a className="ftr__phone" href={`tel:${settings.phone.replace(/\s/g, '')}`}>
                {settings.phone}
              </a>
            )}

            <div className="ftr__social">
              <a href="https://www.facebook.com">Facebook</a>
              <a href="https://www.instagram.com">Instagram</a>
              <a href="https://www.youtube.com">YouTube</a>
            </div>

            <div className="ftr__pay">
              {PAYMENTS.map((method) => (
                <span key={method}>{method}</span>
              ))}
            </div>
          </div>

          <nav className="ftr__col" aria-labelledby="ftr-care">
            <h3 id="ftr-care">Грижа за клиента</h3>
            {CARE_LINKS.map((link) => (
              <a key={link.href} href={link.href}>
                {link.label}
              </a>
            ))}
          </nav>

          <nav className="ftr__col" aria-labelledby="ftr-useful">
            <h3 id="ftr-useful">Полезни връзки</h3>
            {USEFUL_LINKS.map((link) => (
              <a key={link.href} href={link.href}>
                {link.label}
              </a>
            ))}
          </nav>

          <div className="ftr__col">
            <h3>Бюлетин</h3>
            <p className="ftr__about">
              Абонирай се за нашия бюлетин и научавай пръв за нови модели и промоции.
            </p>

            {/* Записването тръгва в Етап 19 заедно с маркетинга. */}
            <form className="ftr__form" onSubmit={(event) => event.preventDefault()}>
              <label htmlFor="nl">Имейл адрес</label>
              <input id="nl" name="email" type="email" placeholder="ime@primer.bg" autoComplete="email" />
              <button type="submit">Абонирай се</button>
            </form>

            <span className="ftr__fine">
              С абонирането приемаш <a href="/poveritelnost">политиката за поверителност</a>.
              Отписваш се с един клик.
            </span>
          </div>
        </div>

        <p className="ftr__copy">
          Всички права запазени. © {new Date().getFullYear()} „Тони Пен“ ЕООД ·
          Онлайн магазин за луксозни пишещи средства
        </p>
      </div>
    </footer>
  );
}