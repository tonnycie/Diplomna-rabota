import type { Adres } from '../../adres';
import { useSiteSettings } from '../../api/settings';
import { IconLock } from '../icons';
import { Stapki } from '../kolichka/Stapki';

type Stapka = 'dostavka' | 'gotovo';

/**
 * Затвореният хедър на плащането (Р138).
 *
 * Четири неща: лого, стъпки, знак за сигурност, телефон. Няма мега меню, няма
 * търсене, няма любими, няма количка.
 *
 * Причината не е естетика. Пълният хедър е десетки изхода от екрана, на който
 * клиентът трябва да остане — Luxapen държи 122 връзки точно тук. Но напълно
 * гол хедър е другата грешка: без телефон и без знак за сигурност доверието
 * пада точно там, където се въвеждат данни.
 *
 * Логото води към началната страница и е ЕДИНСТВЕНИЯТ изход. Това е нарочно:
 * човек, който иска да излезе, трябва да може, но съзнателно.
 */
export function HeaderZaPorachka({ adres, stapka }: { adres: Adres; stapka: Stapka }) {
  const { data: nastroyki } = useSiteSettings();

  const ime = nastroyki?.name ?? 'Перо';
  const telefon = nastroyki?.phone ?? null;

  return (
    <header className="por-hdr">
      <div className="wrap por-hdr__red">
        <a href="/" className="por-hdr__logo" aria-label={`${ime} — начална страница`}>
          {ime}.
        </a>

        <div className="por-hdr__stapki">
          <Stapki stapka={stapka} adres={adres} />
        </div>

        <div className="por-hdr__doverie">
          <span className="por-hdr__znak">
            <IconLock />
            Защитено плащане
          </span>

          {telefon !== null && telefon !== '' && (
            <a className="por-hdr__tel" href={`tel:${telefon.replace(/\s/g, '')}`}>
              {telefon}
            </a>
          )}
        </div>
      </div>
    </header>
  );
}

/**
 * Футърът на плащането: един ред с правните връзки и контакта.
 *
 * Пълният футър тук е осемнайсет връзки и бюлетин — тоест още изходи от
 * екран, който се опитва да задържи. Но правните връзки ОСТАВАТ: човек, който
 * се чуди дали да въведе картата си, търси точно условията за връщане.
 */
export function FooterZaPorachka() {
  const { data: nastroyki } = useSiteSettings();

  const telefon = nastroyki?.phone ?? null;

  return (
    <footer className="por-ftr">
      <div className="wrap por-ftr__red">
        <nav aria-label="Правна информация">
          <a href="/stranica/obshti-usloviya">Общи условия</a>
          <a href="/stranica/politika-za-poveritelnost">Поверителност</a>
          <a href="/stranica/vrashtane">Връщане в 14 дни</a>
          <a href="/stranica/garanciya">Гаранция</a>
        </nav>

        {telefon !== null && telefon !== '' && (
          <p className="por-ftr__kontakt">
            Въпрос? <a href={`tel:${telefon.replace(/\s/g, '')}`}>{telefon}</a>
          </p>
        )}
      </div>
    </footer>
  );
}
