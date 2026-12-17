<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import DocumentViewer, {
		type DocumentViewerDocument,
		type DocumentViewerLabels
	} from '#blocks/DocumentViewer.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en-GB' }: DemoProps = $props();

	const english = {
		labels: {
			title: 'Receipt',
			open: 'Open',
			download: 'Download',
			zoomIn: 'Zoom in',
			zoomOut: 'Zoom out',
			fit: 'Fit to frame',
			loading: 'Loading the document',
			none: { title: 'No document attached', description: 'Attach a receipt to show it beside the expense.' },
			unavailable: {
				title: 'The document cannot be shown',
				description: 'Try again, or open it in a new tab.',
				retry: 'Try again'
			},
			fallback: {
				pdf: 'This browser cannot show the PDF here.',
				file: 'This file type has no preview. Open or download it.'
			},
			units: { bytes: 'B', kilobytes: 'KB', megabytes: 'MB', gigabytes: 'GB' }
		} satisfies DocumentViewerLabels,
		attach: 'Attach receipt',
		retried: 'Try again pressed.'
	};

	const dutch = {
		labels: {
			title: 'Bonnetje',
			open: 'Openen',
			download: 'Downloaden',
			zoomIn: 'Inzoomen',
			zoomOut: 'Uitzoomen',
			fit: 'Passend maken',
			loading: 'Document laden',
			none: { title: 'Geen document gekoppeld', description: 'Koppel een bonnetje om het naast de uitgave te tonen.' },
			unavailable: {
				title: 'Het document kan niet worden getoond',
				description: 'Probeer het opnieuw, of open het in een nieuw tabblad.',
				retry: 'Opnieuw proberen'
			},
			fallback: {
				pdf: 'Deze browser kan de pdf hier niet tonen.',
				file: 'Dit bestandstype heeft geen voorbeeld. Open of download het.'
			},
			units: { bytes: 'B', kilobytes: 'KB', megabytes: 'MB', gigabytes: 'GB' }
		} satisfies DocumentViewerLabels,
		attach: 'Bonnetje koppelen',
		retried: 'Opnieuw proberen gedrukt.'
	};

	const copy = $derived(locale.startsWith('nl') ? dutch : english);

	// Images and a PDF are made in the page, so the Preview needs no assets.
	function drawPng(width: number, height: number, text: string): Promise<string> {
		const canvas = document.createElement('canvas');
		canvas.width = width;
		canvas.height = height;
		const context = canvas.getContext('2d');
		if (context === null) return Promise.reject(new Error('canvas is not available'));
		context.fillStyle = 'Canvas';
		context.fillRect(0, 0, width, height);
		context.fillStyle = 'CanvasText';
		context.font = '28px sans-serif';
		context.fillText(text, 24, 48);
		for (let y = 96; y < height; y += 40) context.fillRect(24, y, width - 48, 2);
		return new Promise((resolve, reject) =>
			canvas.toBlob(
				(blob) => (blob === null ? reject(new Error('no image')) : resolve(URL.createObjectURL(blob))),
				'image/png'
			)
		);
	}

	function pdfDataUri(text: string): string {
		const stream = `BT /F1 18 Tf 24 80 Td (${text}) Tj ET`;
		const objects = [
			'<< /Type /Catalog /Pages 2 0 R >>',
			'<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
			'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 320 160] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>',
			`<< /Length ${stream.length} >>\nstream\n${stream}\nendstream`,
			'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'
		];
		let pdf = '%PDF-1.4\n';
		const offsets: number[] = [];
		objects.forEach((body, index) => {
			offsets.push(pdf.length);
			pdf += `${index + 1} 0 obj\n${body}\nendobj\n`;
		});
		const xref = pdf.length;
		pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`;
		for (const offset of offsets) pdf += `${String(offset).padStart(10, '0')} 00000 n \n`;
		pdf += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
		return `data:application/pdf;base64,${btoa(pdf)}`;
	}

	let receiptUrl = $state<string | null>(null);
	let tallUrl = $state<string | null>(null);
	let retries = $state(0);

	$effect(() => {
		const made: string[] = [];
		let alive = true;
		Promise.all([drawPng(480, 640, 'Receipt 48.90 EUR'), drawPng(480, 1600, 'Statement page 1 of 4')]).then(
			([receipt, tall]) => {
				if (!alive) {
					URL.revokeObjectURL(receipt);
					URL.revokeObjectURL(tall);
					return;
				}
				made.push(receipt, tall);
				receiptUrl = receipt;
				tallUrl = tall;
			}
		);
		return () => {
			alive = false;
			for (const url of made) URL.revokeObjectURL(url);
		};
	});

	const receiptName = $derived(
		stress
			? 'Receipt-travel-meals-and-lodging-for-the-whole-trip-2026-12-10-final-version-2.png'
			: 'Receipt-lunch-2026-12-10.png'
	);
	const pdfDocument: DocumentViewerDocument = {
		name: 'Invoice-2026-0412.pdf',
		mediaType: 'application/pdf',
		url: pdfDataUri('Invoice 2026-0412 EUR 48.90'),
		sizeBytes: 1536
	};
	const unknownDocument: DocumentViewerDocument = {
		name: 'Trip-expenses.xlsx',
		mediaType: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
		url: 'data:application/octet-stream;base64,AAAA',
		sizeBytes: 20480
	};
	// Not a picture: the image fails to load and the viewer draws the unavailable state.
	const brokenDocument: DocumentViewerDocument = {
		name: 'Broken-receipt.png',
		mediaType: 'image/png',
		url: 'data:image/png;base64,AAAA',
		sizeBytes: 512
	};
</script>

{#snippet attachAction()}
	<Button variant="outline" size="sm">{copy.attach}</Button>
{/snippet}

<div class="grid gap-6 md:grid-cols-2">
	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">Ready image</figcaption>
		<DocumentViewer
			labels={copy.labels}
			document={receiptUrl === null ? null : { name: receiptName, mediaType: 'image/png', url: receiptUrl, sizeBytes: 86016 }}
			state={receiptUrl === null ? 'loading' : 'ready'}
		/>
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">Very tall image</figcaption>
		<DocumentViewer
			labels={copy.labels}
			document={tallUrl === null ? null : { name: 'Statement-page-1-of-4.png', mediaType: 'image/png', url: tallUrl, sizeBytes: 3145728 }}
			state={tallUrl === null ? 'loading' : 'ready'}
		/>
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">PDF</figcaption>
		<DocumentViewer labels={copy.labels} document={pdfDocument} />
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">Unknown type</figcaption>
		<DocumentViewer labels={copy.labels} document={unknownDocument} />
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">Image that fails to load</figcaption>
		<DocumentViewer
			labels={copy.labels}
			document={brokenDocument}
			onRetry={() => (retries += 1)}
		/>
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">None, with an action</figcaption>
		<DocumentViewer labels={copy.labels} document={null} actions={attachAction} />
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">Loading</figcaption>
		<DocumentViewer labels={copy.labels} document={null} state="loading" />
	</figure>

	<figure class="min-w-0 space-y-2">
		<figcaption class="text-sm font-medium">Unavailable, with retry</figcaption>
		<DocumentViewer
			labels={copy.labels}
			document={pdfDocument}
			state="unavailable"
			onRetry={() => (retries += 1)}
		/>
		<p class="text-sm" aria-live="polite">{retries > 0 ? copy.retried : ''}</p>
	</figure>
</div>
