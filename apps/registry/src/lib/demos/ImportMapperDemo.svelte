<script lang="ts">
	import ImportMapper, { type ImportMapperLabels, type ImportMapping, type TargetField } from '#blocks/ImportMapper.svelte';
	import { parseCsv, suggestMapping } from '#blocks/import-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');

	// The expense import of the Claimwick product: Dutch headers, a semicolon delimiter, and the fields of one expense line.
	const targets: TargetField[] = [
		{ name: 'date', kind: 'date', required: true, aliases: ['Datum', 'Date'] },
		{ name: 'description', kind: 'text', required: true, aliases: ['Omschrijving', 'Description'] },
		{ name: 'category', kind: 'choice', required: true, choices: ['Travel', 'Meals', 'Lodging'], aliases: ['Categorie', 'Category'] },
		{ name: 'quantity', kind: 'integer', required: false, aliases: ['Aantal', 'Quantity'] },
		{ name: 'amount', kind: 'money', required: true, aliases: ['Bedrag', 'Amount'] },
		{ name: 'note', kind: 'text', required: false, aliases: ['Notitie', 'Note'] }
	];

	// The file a user uploads: a quoted description with a line break, a date that is not a day, a choice that is not one, and an amount with three decimals.
	function expenseCsv(description: string): string {
		return [
			'Datum;Omschrijving;Categorie;Aantal;Bedrag;Notitie',
			`01-12-2026;${description};Travel;1;42.00;`,
			'03-12-2026;"Lunch met de klant',
			'(twee gangen)";Meals;2;37.00;Met bon',
			'31-02-2026;Hotel, een nacht;Lodging;1;129.90;',
			'05-12-2026;Parkeren;Travelling;1;9.000;'
		].join('\n');
	}

	const expenseHeaders = ['Datum', 'Omschrijving', 'Categorie', 'Aantal', 'Bedrag', 'Notitie'];
	const longDescription = 'Taxi van het vliegveld naar de klant in Utrecht, met de wachttijd van het tweede bezoek en de tol';
	const mainParsed = $derived(parseCsv(expenseCsv(stress ? longDescription : 'Taxi van het vliegveld')));
	let mainMapping = $state<ImportMapping>(suggestMapping(expenseHeaders, targets));

	// The same file without the category column: a required field with no column blocks the review.
	const missingParsed = parseCsv('Datum;Omschrijving;Aantal;Bedrag\n01-12-2026;Taxi;1;42.00\n02-12-2026;Parkeren;1;9.00');
	let missingMapping = $state<ImportMapping>(suggestMapping(missingParsed.headers, targets));

	// A file of 5,000 lines: the preview holds to its limit, and the error list holds to its limit.
	const longParsed = parseCsv(
		['Datum;Omschrijving;Categorie;Aantal;Bedrag;Notitie', ...Array.from({ length: 5000 }, (_, index) => `${String((index % 28) + 1).padStart(2, '0')}-11-2026;Regel ${index + 1};Meals;1;${(index % 90) + 1}.50;`)].join('\n')
	);
	let longMapping = $state<ImportMapping>(suggestMapping(longParsed.headers, targets));

	const emptyParsed = parseCsv('');
	let emptyMapping = $state<ImportMapping>(suggestMapping(emptyParsed.headers, targets));

	let mainReady = $state(false);
	let missingReady = $state(false);

	const labels = $derived<ImportMapperLabels>(
		nl
			? {
					mappingCaption: 'Velden koppelen',
					fieldLabel: { date: 'Datum', description: 'Omschrijving', category: 'Categorie', quantity: 'Aantal', amount: 'Bedrag', note: 'Notitie' },
					required: 'Verplicht',
					choose: 'Kies een kolom',
					leaveUnmapped: 'Niet koppelen',
					sample: 'Voorbeeld',
					noValue: 'geen waarde',
					counts: {
						rows: (count) => `${count} rijen`,
						valid: (count) => `${count} geldig`,
						withErrors: (count) => `${count} met een fout`
					},
					blocked: (names) => `Koppel eerst een kolom aan: ${names.join(', ')}`,
					errorsTitle: 'Fouten in het bestand',
					errorLine: (row, field, reason) => `Rij ${row}, ${field}: ${reason}`,
					moreErrors: (count) => `En ${count} fouten meer`,
					reasons: {
						required: 'Verplicht veld is leeg',
						'invalid-integer': 'Geen geheel getal',
						'invalid-decimal': 'Geen getal',
						'invalid-date': 'Geen geldige datum',
						'not-a-choice': 'Geen van de keuzes',
						'too-many-decimals': 'Te veel decimalen voor de valuta'
					},
					preview: 'Voorbeeld van de rijen',
					rowColumn: 'Rij',
					previewCount: (shown, total) => `${shown} van ${total} rijen getoond`,
					invalid: 'Fout',
					empty: { title: 'Het bestand is leeg', description: 'Kies een bestand met een kopregel en ten minste een rij.' },
					loading: 'Het bestand wordt gelezen',
					error: { title: 'Het bestand kon niet worden gelezen', description: 'Kies het bestand opnieuw.' }
				}
			: {
					mappingCaption: 'Map the fields',
					fieldLabel: { date: 'Date', description: 'Description', category: 'Category', quantity: 'Quantity', amount: 'Amount', note: 'Note' },
					required: 'Required',
					choose: 'Choose a column',
					leaveUnmapped: 'Leave unmapped',
					sample: 'Sample',
					noValue: 'no value',
					counts: {
						rows: (count) => `${count} rows`,
						valid: (count) => `${count} valid`,
						withErrors: (count) => `${count} with an error`
					},
					blocked: (names) => `Map a column to continue: ${names.join(', ')}`,
					errorsTitle: 'Errors in the file',
					errorLine: (row, field, reason) => `Row ${row}, ${field}: ${reason}`,
					moreErrors: (count) => `${count} more errors`,
					reasons: {
						required: 'Required field is empty',
						'invalid-integer': 'Not a whole number',
						'invalid-decimal': 'Not a number',
						'invalid-date': 'Not a valid date',
						'not-a-choice': 'Not one of the choices',
						'too-many-decimals': 'Too many decimals for the currency'
					},
					preview: 'Preview of the rows',
					rowColumn: 'Row',
					previewCount: (shown, total) => `${shown} of ${total} rows shown`,
					invalid: 'Error',
					empty: { title: 'The file is empty', description: 'Choose a file with a header row and at least one row.' },
					loading: 'Reading the file',
					error: { title: 'The file could not be read', description: 'Choose the file again.' }
				}
	);

	const readyWord = $derived(nl ? ['Nog niet klaar om te bevestigen', 'Klaar om te bevestigen'] : ['Not ready to commit', 'Ready to commit']);
</script>

<div class="grid gap-6">
	<section class="grid gap-2" aria-label="Mapping">
		<p class="text-sm font-medium">{nl ? 'Koppelen, met kolommen herkend op naam' : 'Mapping, with columns matched by name'}</p>
		<ImportMapper
			headers={mainParsed.headers}
			rows={mainParsed.rows}
			{targets}
			bind:mapping={mainMapping}
			stage="map"
			{labels}
			currency="EUR"
			dateFormat="dmy"
			maxPreviewRows={4}
			maxErrorsShown={3}
		/>
	</section>

	<section class="grid gap-2" aria-label="Review">
		<p class="text-sm font-medium">{nl ? 'Controle, met fouten in de rijen' : 'Review, with errors in the rows'}</p>
		<ImportMapper
			headers={mainParsed.headers}
			rows={mainParsed.rows}
			{targets}
			bind:mapping={mainMapping}
			stage="review"
			{labels}
			currency="EUR"
			dateFormat="dmy"
			maxPreviewRows={4}
			maxErrorsShown={3}
			onReadyChange={(ready) => (mainReady = ready)}
		/>
		<p class="text-sm" aria-live="polite">{mainReady ? readyWord[1] : readyWord[0]}</p>
	</section>

	<section class="grid gap-2" aria-label="Blocked review">
		<p class="text-sm font-medium">{nl ? 'Controle zonder kolom voor een verplicht veld' : 'Review with a required field left unmapped'}</p>
		<ImportMapper
			headers={missingParsed.headers}
			rows={missingParsed.rows}
			{targets}
			bind:mapping={missingMapping}
			stage="review"
			{labels}
			currency="EUR"
			dateFormat="dmy"
			maxPreviewRows={4}
			maxErrorsShown={3}
			onReadyChange={(ready) => (missingReady = ready)}
		/>
		<p class="text-sm" aria-live="polite">{missingReady ? readyWord[1] : readyWord[0]}</p>
	</section>

	<section class="grid gap-2" aria-label="Long file">
		<p class="text-sm font-medium">{nl ? 'Bestand van 5.000 rijen' : 'File of 5,000 rows'}</p>
		<ImportMapper
			headers={longParsed.headers}
			rows={longParsed.rows}
			{targets}
			bind:mapping={longMapping}
			stage="review"
			{labels}
			currency="EUR"
			dateFormat="dmy"
			maxPreviewRows={5}
			maxErrorsShown={3}
		/>
	</section>

	<section class="grid gap-2" aria-label="Empty file">
		<p class="text-sm font-medium">{nl ? 'Leeg bestand' : 'Empty file'}</p>
		<ImportMapper headers={emptyParsed.headers} rows={emptyParsed.rows} {targets} bind:mapping={emptyMapping} stage="map" {labels} maxPreviewRows={4} maxErrorsShown={3} />
	</section>

	<section class="grid gap-2" aria-label="Loading">
		<p class="text-sm font-medium">{nl ? 'Laden' : 'Loading'}</p>
		<ImportMapper headers={[]} rows={[]} {targets} mapping={{}} stage="map" state="loading" {labels} maxPreviewRows={4} maxErrorsShown={3} />
	</section>

	<section class="grid gap-2" aria-label="Error">
		<p class="text-sm font-medium">{nl ? 'Fout' : 'Error'}</p>
		<ImportMapper headers={[]} rows={[]} {targets} mapping={{}} stage="map" state="error" {labels} maxPreviewRows={4} maxErrorsShown={3} />
	</section>
</div>
