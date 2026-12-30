import { PODREDBI_NA_KATALOGA } from '../api/kategorii';
import type { CategoryCreate, CategoryDetail, CategoryFaqRow } from '../api/kategorii';
import { Pole } from '../components/Pole';
import { PoleSnimka } from '../components/PoleSnimka';

/**
 * Полетата на категорията, общи за поп-ъпа „Добавяне на нова категория“ и за
 * пълната форма (`KategoriyaForm`). Стойности + onChange + грешки по полета
 * живеят в екрана; тук са само парчетата, за да не се разминат двете места
 * при бъдеща промяна.
 */

export interface KategoriyaStoynosti {
  name: string;
  slug: string;
  description: string;
  metaTitle: string;
  metaDescription: string;
  imageMediaAssetId: string | null;
  isActive: boolean;
  showInMenu: boolean;
  bottomDescription: string;
  faqTitle: string;
  bannerMediaAssetId: string | null;

  /** Празно значи „стандартната на магазина“. */
  defaultSort: string;
  faqs: CategoryFaqRow[];
}

export const PRAZNI_STOYNOSTI: KategoriyaStoynosti = {
  name: '',
  slug: '',
  description: '',
  metaTitle: '',
  metaDescription: '',
  imageMediaAssetId: null,
  isActive: true,
  showInMenu: true,
  bottomDescription: '',
  faqTitle: '',
  bannerMediaAssetId: null,
  defaultSort: '',
  faqs: [],
};

export function otZapisa(zapis: CategoryDetail): KategoriyaStoynosti {
  return {
    name: zapis.name,
    slug: zapis.slug,
    description: zapis.description ?? '',
    metaTitle: zapis.metaTitle ?? '',
    metaDescription: zapis.metaDescription ?? '',
    imageMediaAssetId: zapis.imageMediaAssetId,
    isActive: zapis.isActive,
    showInMenu: zapis.showInMenu,
    bottomDescription: zapis.bottomDescription ?? '',
    faqTitle: zapis.faqTitle ?? '',
    bannerMediaAssetId: zapis.bannerMediaAssetId,
    defaultSort: zapis.defaultSort ?? '',
    faqs: zapis.faqs.map((red) => ({ question: red.question, answer: red.answer })),
  };
}

/** Празното поле значи „няма стойност“, не низ от нула знака. */
function prazno(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

/**
 * Тялото за create/update. Изцяло празните ЧЗВ редове отпадат: ред, добавен
 * с „Добави въпрос“ и оставен недокоснат, не е грешка на човека.
 */
export function kamTyalo(stoynosti: KategoriyaStoynosti): Omit<CategoryCreate, 'parentId'> {
  return {
    name: stoynosti.name,
    slug: prazno(stoynosti.slug),
    description: prazno(stoynosti.description),
    metaTitle: prazno(stoynosti.metaTitle),
    metaDescription: prazno(stoynosti.metaDescription),
    imageMediaAssetId: stoynosti.imageMediaAssetId,
    isActive: stoynosti.isActive,
    showInMenu: stoynosti.showInMenu,
    bottomDescription: prazno(stoynosti.bottomDescription),
    faqTitle: prazno(stoynosti.faqTitle),
    bannerMediaAssetId: stoynosti.bannerMediaAssetId,
    defaultSort: prazno(stoynosti.defaultSort),
    faqs: stoynosti.faqs
      .filter((red) => red.question.trim() !== '' || red.answer.trim() !== '')
      .map((red) => ({ question: red.question.trim(), answer: red.answer.trim() })),
  };
}

interface PoletaProps {
  stoynosti: KategoriyaStoynosti;
  poPoleta: Record<string, string>;
  onPromyana: (promyana: Partial<KategoriyaStoynosti>) => void;
}

/** Име и кратко име. Подсказката на адреса е различна за нова и за стара. */
export function ImeIAdresPoleta({
  stoynosti,
  poPoleta,
  onPromyana,
  nova,
}: PoletaProps & { nova: boolean }) {
  return (
    <>
      <Pole id="ime" label="Име" required error={poPoleta.name}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.name}
            onChange={(event) => onPromyana({ name: event.target.value })}
            maxLength={200}
          />
        )}
      </Pole>

      <Pole
        id="slug"
        label="Кратко име"
        hint={nova
          ? 'За адреса. Празно значи „извади го от името“: „Писалки с перо“ става pisalki-s-pero.'
          : 'Смяната записва пренасочване 301 от стария адрес — старите връзки не се чупят.'}
        error={poPoleta.slug}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.slug}
            onChange={(event) => onPromyana({ slug: event.target.value })}
            maxLength={200}
            placeholder={nova ? 'по избор' : undefined}
          />
        )}
      </Pole>
    </>
  );
}

export function OpisaniePole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <Pole
      id="opisanie"
      label="Описание"
      hint="Текстът над решетката на категорийната страница. На мобилно влиза в акордеон, но стои в HTML-а."
      error={poPoleta.description}
    >
      {(rekviziti) => (
        <textarea
          {...rekviziti}
          className="forma__vhod"
          rows={5}
          value={stoynosti.description}
          onChange={(event) => onPromyana({ description: event.target.value })}
          maxLength={8000}
        />
      )}
    </Pole>
  );
}

export function PlochkaPole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <PoleSnimka
      label="Картинка"
      izbrano={stoynosti.imageMediaAssetId}
      hint="Плочката на категорията: показва се в решетката с подкатегории на витрината."
      error={poPoleta.imageMediaAssetId}
      onSmyana={(izbrano) => onPromyana({ imageMediaAssetId: izbrano })}
    />
  );
}

export function BanerPole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <PoleSnimka
      label="Банер"
      izbrano={stoynosti.bannerMediaAssetId}
      hint="По избор: широка снимка за горния край на категорийната страница, отделна от плочката."
      error={poPoleta.bannerMediaAssetId}
      onSmyana={(izbrano) => onPromyana({ bannerMediaAssetId: izbrano })}
    />
  );
}

export function DolnoOpisaniePole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <Pole
      id="dolno-opisanie"
      label="Долно описание"
      hint="По избор: текст ПОД продуктовия списък — мястото за дългото SEO съдържание, без да бута решетката."
      error={poPoleta.bottomDescription}
    >
      {(rekviziti) => (
        <textarea
          {...rekviziti}
          className="forma__vhod"
          rows={5}
          value={stoynosti.bottomDescription}
          onChange={(event) => onPromyana({ bottomDescription: event.target.value })}
          maxLength={8000}
        />
      )}
    </Pole>
  );
}

export function SeoPoleta({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <>
      <Pole
        id="meta-zaglavie"
        label="SEO заглавие"
        hint="Празно значи, че заглавието се прави от името на категорията."
        error={poPoleta.metaTitle}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.metaTitle}
            onChange={(event) => onPromyana({ metaTitle: event.target.value })}
            maxLength={200}
          />
        )}
      </Pole>

      <Pole
        id="meta-opisanie"
        label="SEO описание"
        hint="До 400 знака. Търсачката показва първите около 160."
        error={poPoleta.metaDescription}
      >
        {(rekviziti) => (
          <textarea
            {...rekviziti}
            className="forma__vhod"
            rows={3}
            value={stoynosti.metaDescription}
            onChange={(event) => onPromyana({ metaDescription: event.target.value })}
            maxLength={400}
          />
        )}
      </Pole>
    </>
  );
}

export function FlagovePoleta({ stoynosti, onPromyana }: PoletaProps) {
  return (
    <div className="forma__pole">
      <label className="taks-forma__kutiyka">
        <input
          type="checkbox"
          checked={stoynosti.isActive}
          onChange={(event) => onPromyana({ isActive: event.target.checked })}
        />
        Активна — вижда се на витрината
      </label>

      <label className="taks-forma__kutiyka">
        <input
          type="checkbox"
          checked={stoynosti.showInMenu}
          onChange={(event) => onPromyana({ showInMenu: event.target.checked })}
        />
        В менюто
      </label>

      <p className="forma__podskazka">
        Двата флага са отделни: категория може да е достъпна по адрес и да я няма в
        менюто — например сезонна. Менюто и блокът с подкатегории в страницата четат
        един и същи флаг.
      </p>
    </div>
  );
}

export function PodredbaPoPodrazbiranePole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <Pole
      id="podredba-po-podrazbirane"
      label="Подредба на продуктите по подразбиране"
      hint="С коя подредба се отваря категорията. „Стандартната“ е тази на магазина — „Препоръчани“."
      error={poPoleta.defaultSort}
    >
      {(rekviziti) => (
        <select
          {...rekviziti}
          className="forma__vhod"
          value={stoynosti.defaultSort}
          onChange={(event) => onPromyana({ defaultSort: event.target.value })}
        >
          <option value="">— стандартната на магазина —</option>

          {PODREDBI_NA_KATALOGA.map((podredba) => (
            <option key={podredba.value} value={podredba.value}>
              {podredba.label}
            </option>
          ))}
        </select>
      )}
    </Pole>
  );
}

/**
 * Редакторът иска само ЧЗВ парчето от стойностите — така го ползват и
 * марките, чиито останали полета са други. Редът е същата двойка
 * въпрос/отговор и при марките (`BrandFaqRow` е структурно същият тип).
 */
interface ChzvProps {
  stoynosti: { faqTitle: string; faqs: CategoryFaqRow[] };
  poPoleta: Record<string, string>;
  onPromyana: (promyana: { faqTitle?: string; faqs?: CategoryFaqRow[] }) => void;
}

/**
 * Редакторът на „Често задавани въпроси“: продължението на заглавието +
 * редове въпрос/отговор с добавяне, махане и пренареждане (нагоре/надолу
 * стига, без влачене). Отделен е, защото го ползват поп-ъпите и пълните
 * форми — и на категориите, и на марките — и местата не бива да се разминат.
 */
export function ChzvRedaktor({ stoynosti, poPoleta, onPromyana }: ChzvProps) {
  const redove = stoynosti.faqs;

  function smeniRed(nomer: number, promyana: Partial<CategoryFaqRow>) {
    onPromyana({
      faqs: redove.map((red, tozi) => (tozi === nomer ? { ...red, ...promyana } : red)),
    });
  }

  function mahni(nomer: number) {
    onPromyana({ faqs: redove.filter((_red, tozi) => tozi !== nomer) });
  }

  /** Разменя реда със съседа му. Краищата не въртят: ↑ на първия не прави нищо. */
  function premesti(nomer: number, posoka: -1 | 1) {
    const nov = nomer + posoka;

    if (nov < 0 || nov >= redove.length) {
      return;
    }

    const novi = [...redove];

    [novi[nomer], novi[nov]] = [novi[nov]!, novi[nomer]!];
    onPromyana({ faqs: novi });
  }

  return (
    <div className="forma__pole">
      <Pole
        id="chzv-zaglavie"
        label="Често задавани въпроси за"
        hint="Само продължението: витрината сглобява цялото заглавие — „Често задавани въпроси за писалките с перо“."
        error={poPoleta.faqTitle}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.faqTitle}
            onChange={(event) => onPromyana({ faqTitle: event.target.value })}
            maxLength={200}
            placeholder="например: писалките с перо"
          />
        )}
      </Pole>

      {poPoleta.faqs && (
        <p className="forma__greshka" role="alert">
          {poPoleta.faqs}
        </p>
      )}

      {redove.map((red, nomer) => (
        <div className="chzv__red" key={nomer}>
          <div className="chzv__poleta">
            <Pole
              id={`chzv-${nomer}-vapros`}
              label={`Въпрос ${nomer + 1}`}
              error={poPoleta[`faqs[${nomer}].Question`]}
            >
              {(rekviziti) => (
                <input
                  {...rekviziti}
                  className="forma__vhod"
                  type="text"
                  value={red.question}
                  onChange={(event) => smeniRed(nomer, { question: event.target.value })}
                  maxLength={300}
                />
              )}
            </Pole>

            <Pole
              id={`chzv-${nomer}-otgovor`}
              label="Отговор"
              error={poPoleta[`faqs[${nomer}].Answer`]}
            >
              {(rekviziti) => (
                <textarea
                  {...rekviziti}
                  className="forma__vhod"
                  rows={3}
                  value={red.answer}
                  onChange={(event) => smeniRed(nomer, { answer: event.target.value })}
                  maxLength={4000}
                />
              )}
            </Pole>
          </div>

          <div className="chzv__butoni">
            <button
              type="button"
              className="forma__but"
              disabled={nomer === 0}
              aria-label={`Премести въпрос ${nomer + 1} нагоре`}
              onClick={() => premesti(nomer, -1)}
            >
              ↑
            </button>

            <button
              type="button"
              className="forma__but"
              disabled={nomer === redove.length - 1}
              aria-label={`Премести въпрос ${nomer + 1} надолу`}
              onClick={() => premesti(nomer, 1)}
            >
              ↓
            </button>

            <button
              type="button"
              className="forma__but"
              aria-label={`Махни въпрос ${nomer + 1}`}
              onClick={() => mahni(nomer)}
            >
              Махни
            </button>
          </div>
        </div>
      ))}

      <button
        type="button"
        className="forma__but"
        onClick={() => onPromyana({ faqs: [...redove, { question: '', answer: '' }] })}
      >
        Добави въпрос
      </button>

      <p className="forma__podskazka">
        Блокът се показва под продуктовия списък. Празен списък значи „без ЧЗВ“.
      </p>
    </div>
  );
}
