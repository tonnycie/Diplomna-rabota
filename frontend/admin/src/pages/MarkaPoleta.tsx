import type { BrandCreate, BrandDetail, BrandFaqRow, BrandListItem } from '../api/marki';
import { Pole } from '../components/Pole';
import { PoleSnimka } from '../components/PoleSnimka';

/**
 * Полетата на марката, общи за поп-ъпа „Добавяне на нова търговска марка“ и
 * за пълната форма (`MarkaForm`). Стойности + onChange + грешки по полета
 * живеят в екрана; тук са само парчетата, за да не се разминат двете места
 * при бъдеща промяна — същият модел като `KategoriyaPoleta`.
 */

export interface MarkaStoynosti {
  name: string;
  slug: string;
  description: string;
  metaTitle: string;
  metaDescription: string;
  logoMediaAssetId: string | null;
  bannerMediaAssetId: string | null;
  bottomDescription: string;
  faqTitle: string;
  faqs: BrandFaqRow[];
  isActive: boolean;
}

export const PRAZNI_STOYNOSTI: MarkaStoynosti = {
  name: '',
  slug: '',
  description: '',
  metaTitle: '',
  metaDescription: '',
  logoMediaAssetId: null,
  bannerMediaAssetId: null,
  bottomDescription: '',
  faqTitle: '',
  faqs: [],
  isActive: true,
};

export function otZapisa(zapis: BrandDetail): MarkaStoynosti {
  return {
    name: zapis.name,
    slug: zapis.slug,
    description: zapis.description ?? '',
    metaTitle: zapis.metaTitle ?? '',
    metaDescription: zapis.metaDescription ?? '',
    logoMediaAssetId: zapis.logoMediaAssetId,
    bannerMediaAssetId: zapis.bannerMediaAssetId,
    bottomDescription: zapis.bottomDescription ?? '',
    faqTitle: zapis.faqTitle ?? '',
    faqs: zapis.faqs.map((red) => ({ question: red.question, answer: red.answer })),
    isActive: zapis.isActive,
  };
}

/** Празното поле значи „няма стойност“, не низ от нула знака. */
function prazno(stoynost: string): string | null {
  const izchisteno = stoynost.trim();

  return izchisteno.length === 0 ? null : izchisteno;
}

/**
 * Тялото за create/update. Изцяло празните ЧЗВ редове отпадат: ред, добавен
 * с „Добави въпрос“ и оставен недокоснат, не е грешка на човека. Родителят
 * е на екрана (падащото „Главна марка“), не тук.
 */
export function kamTyalo(stoynosti: MarkaStoynosti): Omit<BrandCreate, 'parentId'> {
  return {
    name: stoynosti.name,
    slug: prazno(stoynosti.slug),
    description: prazno(stoynosti.description),
    metaTitle: prazno(stoynosti.metaTitle),
    metaDescription: prazno(stoynosti.metaDescription),
    logoMediaAssetId: stoynosti.logoMediaAssetId,
    bannerMediaAssetId: stoynosti.bannerMediaAssetId,
    bottomDescription: prazno(stoynosti.bottomDescription),
    faqTitle: prazno(stoynosti.faqTitle),
    faqs: stoynosti.faqs
      .filter((red) => red.question.trim() !== '' || red.answer.trim() !== '')
      .map((red) => ({ question: red.question.trim(), answer: red.answer.trim() })),
    isActive: stoynosti.isActive,
  };
}

interface PoletaProps {
  stoynosti: MarkaStoynosti;
  poPoleta: Record<string, string>;
  onPromyana: (promyana: Partial<MarkaStoynosti>) => void;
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
      <Pole id="marka-ime" label="Име" required error={poPoleta.name}>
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
        id="marka-slug"
        label="Кратко име"
        hint={nova
          ? 'За адреса. Празно значи „извади го от името“: „Писалки Перо“ става pisalki-pero.'
          : 'Смяната записва 301 — и за марката, и за всяка нейна серия: адресът им съдържа този.'}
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

/**
 * Падащото „Главна марка“: главните плътно вляво, подмарките с отстъп — но
 * неизбираеми, защото нивата са две (подмарка не може да има свои подмарки).
 * Марката не може да избере и себе си. Списъкът идва от екрана, за да се
 * чете чак при отваряне.
 */
export function GlavnaMarkaPole({
  redove,
  stoynost,
  bezSebeSi,
  zaklyuchena,
  poPoleta,
  onPromyana,
}: {
  redove: BrandListItem[];
  stoynost: string;
  bezSebeSi?: string;
  zaklyuchena?: boolean;
  poPoleta: Record<string, string>;
  onPromyana: (parentId: string) => void;
}) {
  return (
    <Pole
      id="marka-roditel"
      label="Главна марка"
      hint={zaklyuchena
        ? 'Марка с подмарки не може сама да стане подмарка. Премести първо тях.'
        : 'До две нива: марка → подмарка. Подмарките в списъка са неизбираеми.'}
      error={poPoleta.parentId}
    >
      {(rekviziti) => (
        <select
          {...rekviziti}
          className="forma__vhod"
          value={stoynost}
          disabled={zaklyuchena}
          onChange={(event) => onPromyana(event.target.value)}
        >
          <option value="">— без —</option>

          {redove
            .filter((red) => red.id !== bezSebeSi)
            .map((red) => (
              <option
                key={red.id}
                value={red.id}
                // Подмарка не може да е родител: по-добре неизбираема опция,
                // отколкото отказ след записа.
                disabled={red.parentId !== null}
              >
                {'\u00A0'.repeat(red.depth * 3)}
                {red.name}
              </option>
            ))}
        </select>
      )}
    </Pole>
  );
}

export function OpisaniePole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <Pole
      id="marka-opisanie"
      label="Описание"
      hint="Текстът над решетката на марковата страница."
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

export function LogoPole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <PoleSnimka
      label="Картинка"
      izbrano={stoynosti.logoMediaAssetId}
      hint="Логото на марката: показва се в таблицата и на витрината."
      error={poPoleta.logoMediaAssetId}
      onSmyana={(izbrano) => onPromyana({ logoMediaAssetId: izbrano })}
    />
  );
}

export function BanerPole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <PoleSnimka
      label="Банер"
      izbrano={stoynosti.bannerMediaAssetId}
      hint="По избор: широка снимка за горния край на марковата страница, отделна от логото."
      error={poPoleta.bannerMediaAssetId}
      onSmyana={(izbrano) => onPromyana({ bannerMediaAssetId: izbrano })}
    />
  );
}

export function DolnoOpisaniePole({ stoynosti, poPoleta, onPromyana }: PoletaProps) {
  return (
    <Pole
      id="marka-dolno-opisanie"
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
        id="marka-meta-zaglavie"
        label="SEO заглавие"
        hint="Празно значи, че заглавието се прави от името на марката."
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
        id="marka-meta-opisanie"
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

export function AktivnaPole({ stoynosti, onPromyana }: PoletaProps) {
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
    </div>
  );
}
