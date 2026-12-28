import type { Adres } from '../adres';
import { ApiError } from '../api/client';
import { redZaSroka, useOpciiZaPorachka } from '../api/dostavka';
import { imaSekciya, sVariant, useProdukt } from '../api/produkt';
import { Galeriya } from '../components/produkt/Galeriya';
import {
  Akcenti,
  Opisanie,
  PravniBlok,
  Specifikacii,
  SvarzaniProdukti,
} from '../components/produkt/Sadarzhanie';
import { TekstSPoveche } from '../components/produkt/TekstSPoveche';
import { VariaciiProdukti } from '../components/produkt/VariaciiProdukti';
import {
  CenaBlok,
  GraviranePanel,
  Nalichnost,
  Variacii,
} from '../components/produkt/ZonaNaPokupkata';
import { ZonaNaDeystvieto } from '../components/produkt/ZonaNaDeystvieto';
import './Produkt.css';

/**
 * Продуктовата страница (Ф2.10).
 *
 * Подредбата е пластовете от проучването, в техния ред, и **пласт I не се
 * разкъсва**: галерия, заглавен блок, цена, вариации, гравиране и наличност
 * стоят в първия екран на десктоп. Елемент, изваден оттам надолу, спира да
 * работи — затова нищо от тях не е в акордеон и нищо не чака скрол.
 *
 * Какво още го няма и защо:
 * — **отзивите** и въпросите чакат Етап 16 и 15;
 * — **доставка и връщане в детайл** чакат checkout екрана, Етап 12; лентата
 *   за сигурност вече носи най-ранната ДАТА (Етап 11).
 *
 * Секциите, които МОГАТ да отпаднат, се питат от `sections` — списък, дошъл
 * от сървъра (матрицата 11.3). Витрината не преценява сама: сървърното
 * рендиране чете същия списък и двете трябва да покажат едно.
 */
export function ProduktPage({ adres }: { adres: Adres }) {
  const { data, isPending, error } = useProdukt(adres.path, adres.search);

  // Срокът се чете ВЕДНЪЖ на страница, не на вариант: датата зависи от метода
  // на доставка и от календара, не от цвета на писалката. Крайната точка е
  // анонимна и само чете бисквитката — гледането на продукт не създава
  // количка.
  const srokNaDostavka = redZaSroka(useOpciiZaPorachka(adres.path));

  // Паднала връзка при презареждане не скрива отворената страница: в края на
  // промоцията тя пита сама (Р202), без клиентът да е натиснал нещо. Отказът на
  // сървъра я скрива: продуктът е свален.
  const otkazan = error instanceof ApiError && error.status < 500;

  if (error !== null && (data === undefined || otkazan)) {
    return (
      <main className="wrap produkt" id="sadarzhanie">
        <h1>Продуктът не се зареди</h1>
        <p>
          Опитайте пак след малко. Ако сте дошли от стара връзка, продуктът може да е
          свален от продажба.
        </p>
      </main>
    );
  }

  if (data === undefined) {
    return (
      <main className="wrap produkt" id="sadarzhanie">
        <p className="produkt__zarezhda">{isPending ? 'Зарежда…' : ''}</p>
      </main>
    );
  }

  function izberi(sku: string | null) {
    adres.idi(sVariant(adres.path, sku));
  }

  return (
    <>
      <div className="wrap produkt__glava">
        {data.breadcrumbs.length > 0 && (
          <nav aria-label="Навигационна пътека">
            <ol className="trohi">
              {data.breadcrumbs.map((troha, nomer) => (
                <li key={troha.url}>
                  {nomer === data.breadcrumbs.length - 1 ? (
                    <span aria-current="page">{troha.name}</span>
                  ) : (
                    <a href={troha.url}>{troha.name}</a>
                  )}
                </li>
              ))}
            </ol>
          </nav>
        )}
      </div>

      <main className="wrap produkt" id="sadarzhanie">
        {/* ПЛАСТ I — ядро на покупката. Две колони на десктоп, една на
            телефон; и двете са в първия екран. */}
        <div className="produkt__yadro">
          <Galeriya
            snimki={data.gallery}
            aktivna={data.activeImageId}
            ime={data.name}
            spin={data.spinImageUrls}
          />

          <div className="produkt__kupuvane">
            <header className="produkt__zaglavie">
              <p className="produkt__marka">
                {data.brandUrl !== null ? (
                  <a href={data.brandUrl}>{data.brandName}</a>
                ) : (
                  <span>{data.brandName}</span>
                )}
                {data.seriesUrl !== null && (
                  <>
                    <span aria-hidden="true"> · </span>
                    <a href={data.seriesUrl}>{data.seriesName}</a>
                  </>
                )}
              </p>

              <h1>{data.name}</h1>

              {data.variant?.sku !== null && data.variant !== null && (
                <p className="produkt__sku">Артикулен номер: {data.variant.sku}</p>
              )}
            </header>

            {data.variant !== null && <CenaBlok variant={data.variant} />}

            {/* Краткото описание (Р198). Ключът е като при описанието долу. */}
            {data.shortDescription && (
              <TekstSPoveche
                key={`kratko-${data.id}`}
                html={data.shortDescription}
                more={data.shortDescriptionMore}
              />
            )}

            {imaSekciya(data, 'Variants') && (
              <Variacii stranica={data} onIzbor={izberi} />
            )}

            {/* Вариациите като отделни продукти (Р221): на мястото на
                старата секция, след краткото описание, преди наличността. */}
            {imaSekciya(data, 'VariantLinks') && <VariaciiProdukti stranica={data} />}

            {data.variant !== null && <Nalichnost variant={data.variant} />}

            {imaSekciya(data, 'Engraving') && data.engraving !== null && (
              <GraviranePanel gravirane={data.engraving} />
            )}

            {/* Зоната на действието (секция 7) и залепената лента (секция 22),
                Етап 10. Входът за гравиране е вътре в нея, а не в панела
                по-горе: панелът ОБЯСНЯВА условията, зоната ПРИЕМА текста, и
                двете са на разстояние едно око. */}
            {data.variant !== null && (
              <ZonaNaDeystvieto
                stranica={data}
                variant={data.variant}
                gravirane={imaSekciya(data, 'Engraving') ? data.engraving : null}
                adres={adres}
              />
            )}

            {/* Лента за сигурност (секция 8). Четвъртото твърдение влиза в
                Етап 11: срокът вече е КОНКРЕТНА ДАТА, не „1–2 работни дни“.
                Датата се явява само когато е изчислена — празно място е
                по-добро от „зарежда се“ в лента, която се чете с крайчеца на
                окото. */}
            <ul className="produkt__sigurnost">
              <li>Оригинален продукт</li>
              <li>Гаранция 2 години</li>
              <li>14 дни за връщане</li>
              {srokNaDostavka !== null && <li>{srokNaDostavka}</li>}
            </ul>
          </div>
        </div>

        {/* ПЛАСТ II — убеждаване. */}
        {imaSekciya(data, 'Highlights') && <Akcenti redove={data.highlights} />}
        {/* Ключът е продуктът, не вариантът (Р197): друг цвят не затваря
            отвореното описание, а друг продукт започва затворен. */}
        <Opisanie key={data.id} html={data.description} more={data.descriptionMore} />

        {/* ПЛАСТ III — проверка. */}
        {data.specs.length > 0 && <Specifikacii grupi={data.specs} />}
        <PravniBlok danni={data.legal} />

        {/* ПЛАСТ V — задържане. Никога над пласт IV. */}
        {imaSekciya(data, 'Compatible') && (
          <SvarzaniProdukti zaglavie="Съвместими консумативи" karti={data.compatible} />
        )}

        {imaSekciya(data, 'FitsWith') && (
          <SvarzaniProdukti zaglavie="Подходящо за" karti={data.fitsWith} />
        )}

        {imaSekciya(data, 'Upsells') && (
          <SvarzaniProdukti zaglavie="От по-висок клас" karti={data.upsells} />
        )}

        {imaSekciya(data, 'Alternatives') && (
          <SvarzaniProdukti zaglavie="Други от същата категория" karti={data.alternatives} />
        )}
      </main>
    </>
  );
}
