import { InjectionToken } from '@angular/core';
import { MIN_ENCRYPTED_BLOB_BYTES } from './photo-crypto.service';

/** Maximum longest-edge dimension for the full comparison/gallery view, in pixels */
export const PHOTO_VIEW_MAX_EDGE = 1600;
/** Maximum longest-edge dimension for the gallery thumbnail, in pixels */
export const PHOTO_THUMB_MAX_EDGE = 400;

/** Plaintext size ceilings leaving headroom for the 29-byte encryption envelope (backend limits: 512 KB / 3 MB) */
export const MAX_THUMB_PLAINTEXT_BYTES = 512 * 1024 - MIN_ENCRYPTED_BLOB_BYTES;
export const MAX_VIEW_PLAINTEXT_BYTES = 3 * 1024 * 1024 - MIN_ENCRYPTED_BLOB_BYTES;

const VIEW_QUALITY_STEPS = [0.85, 0.72, 0.58];
const THUMB_QUALITY_STEPS = [0.8, 0.65, 0.5];

export interface Dimensions {
    width: number;
    height: number;
}

export interface ProcessedProgressPhoto {
    /** Resized thumbnail blob (<= 400 px longest edge, EXIF stripped) */
    thumb: Blob;
    /** Resized full view blob (<= 1600 px longest edge, EXIF stripped) */
    view: Blob;
    /** Final rendered dimensions of the view image */
    viewDimensions: Dimensions;
    /** Final rendered dimensions of the thumbnail image */
    thumbDimensions: Dimensions;
    /** Output MIME type ('image/webp' or 'image/jpeg') */
    mimeType: string;
}

/** Minimal bitmap surface needed for drawing and cleanup (matches native ImageBitmap) */
export interface DecodedBitmap {
    readonly width: number;
    readonly height: number;
    close(): void;
}

/** Minimal 2D canvas surface so processing can be tested cleanly in jsdom without native canvas binaries */
export interface RenderCanvas {
    width: number;
    height: number;
    getContext(contextId: '2d'): {
        imageSmoothingEnabled: boolean;
        imageSmoothingQuality: ImageSmoothingQuality;
        drawImage(image: unknown, dx: number, dy: number, dw: number, dh: number): void;
    } | null;
    toBlob(callback: BlobCallback, type?: string, quality?: number): void;
}

export interface PhotoProcessingDependencies {
    decodeBitmap?: (file: Blob) => Promise<DecodedBitmap>;
    createCanvas?: () => RenderCanvas;
}

export class PhotoProcessingError extends Error {
    constructor(message: string) {
        super(message);
        this.name = 'PhotoProcessingError';
    }
}

/**
 * Scales dimensions so the longest edge does not exceed maxEdge while preserving aspect ratio.
 * Never upscales images that are already smaller than maxEdge.
 */
export function computeResizedDimensions(width: number, height: number, maxEdge: number): Dimensions {
    if (!Number.isFinite(width) || !Number.isFinite(height) || width <= 0 || height <= 0) {
        throw new PhotoProcessingError('Dimensiones de imagen no válidas');
    }
    if (!Number.isFinite(maxEdge) || maxEdge <= 0) {
        throw new PhotoProcessingError('Límite de tamaño de imagen no válido');
    }

    const longestEdge = Math.max(width, height);
    if (longestEdge <= maxEdge) {
        return { width: Math.round(width), height: Math.round(height) };
    }

    const scale = maxEdge / longestEdge;
    return {
        width: Math.max(1, Math.round(width * scale)),
        height: Math.max(1, Math.round(height * scale)),
    };
}

/**
 * Processes a user-selected image entirely in the browser before encryption:
 * 1. Decodes with EXIF orientation applied (createImageBitmap 'from-image').
 * 2. Redraws onto a clean <canvas> at max 1600 px (view) and 400 px (thumb), stripping all EXIF/GPS metadata.
 * 3. Encodes as WebP (falling back to JPEG if the browser does not support WebP encoding),
 *    stepping down quality if needed to stay within backend blob size limits.
 */
export async function processProgressPhoto(
    file: Blob,
    deps: PhotoProcessingDependencies = {}
): Promise<ProcessedProgressPhoto> {
    if (!file || file.size === 0) {
        throw new PhotoProcessingError('El archivo de imagen está vacío');
    }

    const decodeBitmap = deps.decodeBitmap ?? defaultDecodeBitmap;
    const createCanvas = deps.createCanvas ?? defaultCreateCanvas;

    let bitmap: DecodedBitmap;
    try {
        bitmap = await decodeBitmap(file);
    } catch {
        throw new PhotoProcessingError('No se pudo leer la imagen. Prueba con un archivo JPG, PNG o WebP');
    }

    try {
        const viewDimensions = computeResizedDimensions(bitmap.width, bitmap.height, PHOTO_VIEW_MAX_EDGE);
        const thumbDimensions = computeResizedDimensions(bitmap.width, bitmap.height, PHOTO_THUMB_MAX_EDGE);

        const view = await renderVariant(
            bitmap,
            viewDimensions,
            VIEW_QUALITY_STEPS,
            MAX_VIEW_PLAINTEXT_BYTES,
            createCanvas
        );
        const thumb = await renderVariant(
            bitmap,
            thumbDimensions,
            THUMB_QUALITY_STEPS,
            MAX_THUMB_PLAINTEXT_BYTES,
            createCanvas
        );

        return {
            thumb,
            view,
            viewDimensions,
            thumbDimensions,
            mimeType: view.type || 'image/jpeg',
        };
    } finally {
        bitmap.close();
    }
}

async function renderVariant(
    bitmap: DecodedBitmap,
    dimensions: Dimensions,
    qualitySteps: readonly number[],
    maxBytes: number,
    createCanvas: () => RenderCanvas
): Promise<Blob> {
    const canvas = createCanvas();
    canvas.width = dimensions.width;
    canvas.height = dimensions.height;

    const ctx = canvas.getContext('2d');
    if (!ctx) {
        throw new PhotoProcessingError('No se pudo inicializar el lienzo para procesar la imagen');
    }

    ctx.imageSmoothingEnabled = true;
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(bitmap, 0, 0, dimensions.width, dimensions.height);

    let lastBlob: Blob | null = null;
    for (const quality of qualitySteps) {
        const blob = await encodeCanvas(canvas, quality);
        lastBlob = blob;
        if (blob.size <= maxBytes) {
            return blob;
        }
    }

    throw new PhotoProcessingError(
        `La imagen supera el tamaño máximo permitido incluso tras comprimirla (${lastBlob?.size ?? 0} bytes)`
    );
}

async function encodeCanvas(canvas: RenderCanvas, quality: number): Promise<Blob> {
    // Prefer WebP for best quality/size ratio; fall back to JPEG when the browser cannot encode WebP
    const webp = await canvasToBlob(canvas, 'image/webp', quality);
    if (webp && webp.size > 0 && webp.type === 'image/webp') {
        return webp;
    }

    const jpeg = await canvasToBlob(canvas, 'image/jpeg', quality);
    if (jpeg && jpeg.size > 0) {
        return jpeg;
    }

    throw new PhotoProcessingError('No se pudo codificar la imagen procesada');
}

function canvasToBlob(canvas: RenderCanvas, type: string, quality: number): Promise<Blob | null> {
    return new Promise<Blob | null>((resolve) => {
        canvas.toBlob((blob) => resolve(blob), type, quality);
    });
}

async function defaultDecodeBitmap(file: Blob): Promise<DecodedBitmap> {
    if (typeof createImageBitmap !== 'function') {
        throw new PhotoProcessingError('Este navegador no soporta createImageBitmap');
    }
    return createImageBitmap(file, { imageOrientation: 'from-image' });
}

function defaultCreateCanvas(): RenderCanvas {
    if (typeof document === 'undefined') {
        throw new PhotoProcessingError('Canvas no está disponible fuera del navegador');
    }
    return document.createElement('canvas');
}

export type PhotoProcessorFn = (file: Blob) => Promise<ProcessedProgressPhoto>;

/** Injectable token for image processing so store unit tests can stub canvas rendering cleanly in jsdom */
export const PHOTO_PROCESSOR = new InjectionToken<PhotoProcessorFn>('PHOTO_PROCESSOR', {
    providedIn: 'root',
    factory: () => (file: Blob) => processProgressPhoto(file),
});
