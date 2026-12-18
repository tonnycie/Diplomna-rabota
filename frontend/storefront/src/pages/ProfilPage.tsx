import type { Adres } from '../adres';
import { useVhodat } from '../auth/Vhodat';
import { ProfilAdresi } from '../components/profil/ProfilAdresi';
import { ProfilNastroyki } from '../components/profil/ProfilNastroyki';
import { ProfilPorachki } from '../components/profil/ProfilPorachki';
import { ProfilPregled } from '../components/profil/ProfilPregled';
import { Vrazka } from '../navigaciya';
import './Profil.css';

/**
 * Профилната зона (Етап 9). Рамката е КОМПОНЕНТ, не маршрут: навигацията
 * отстрани е еднаква за четирите екрана, а кой от тях се рисува, се решава по
 * адреса — същото, както в `App`.
 *
 * Това е и причината router да не влезе (вж. бележката в `App.tsx`): вложената
 * рамка не иска маршрутизатор, тя иска общ компонент.
 */
export function ProfilPage({ adres }: { adres: Adres }) {
  const { potrebitel, izlez } = useVhodat();

  const ime = potrebitel?.firstName ?? potrebitel?.email ?? '';

  return (
    <main className="wrap pf-zona" id="sadarzhanie">
      <div className="pf-glava">
        <h1>Моят профил</h1>
        {ime === '' ? null : <p className="pf-zdravey">Здравей, {ime}.</p>}
      </div>

      <div className="pf-reshetka">
        <nav className="pf-menu" aria-label="Профил">
          <ul>
            <li>
              <Vrazka
                adres={adres}
                kam="/profil"
                aria-current={adres.path === '/profil' ? 'page' : undefined}
              >
                Преглед
              </Vrazka>
            </li>
            <li>
              <Vrazka
                adres={adres}
                kam="/profil/porachki"
                aria-current={adres.path === '/profil/porachki' ? 'page' : undefined}
              >
                Моите поръчки
              </Vrazka>
            </li>
            <li>
              <Vrazka
                adres={adres}
                kam="/profil/adresi"
                aria-current={adres.path === '/profil/adresi' ? 'page' : undefined}
              >
                Моите адреси
              </Vrazka>
            </li>
            <li>
              <Vrazka
                adres={adres}
                kam="/profil/nastroyki"
                aria-current={adres.path === '/profil/nastroyki' ? 'page' : undefined}
              >
                Настройки
              </Vrazka>
            </li>
          </ul>

          {/*
            Любимите са Фаза E. Връзката стои НЕАКТИВНА и казва защо, вместо да
            води към празен екран: същото правило като при филтър с нула
            резултата (Р61) — скритото кара човека да мисли, че го няма изобщо.
          */}
          <p className="pf-skoro">Любими — скоро.</p>

          <button type="button" className="pf-izhod" onClick={() => void izlez()}>
            Изход
          </button>
        </nav>

        <div className="pf-sadarzhanie">{ekranat()}</div>
      </div>
    </main>
  );

  function ekranat() {
    if (adres.path === '/profil/porachki') {
      return <ProfilPorachki adres={adres} />;
    }

    if (adres.path === '/profil/adresi') {
      return <ProfilAdresi />;
    }

    if (adres.path === '/profil/nastroyki') {
      return <ProfilNastroyki />;
    }

    return <ProfilPregled adres={adres} />;
  }
}
