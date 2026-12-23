import { InjectionToken } from '@angular/core';
import { computeResizedDimensions, DecodedBitmap, PhotoProcessingError } from './photo-processing';

/** Longest edge sent to the vision model: plenty of detail for body fat estimation while keeping tokens low */
export const AI_PHOTO_MAX_EDGE = 768;
/** Max compressed size per image sent to the estimation endpoint (matching Kestrel/Caddy 5 MB total cap) */
export const AI_PHOTO_MAX_BYTES = 700 * 1024;

const AI_QUALITY_STEPS = [0.82, 0.7, 0.56];
const ANALYSIS_MAX_EDGE = 256;

export const MIN_ACCEPTABLE_SHORT_EDGE = 250;
export const MIN_LUMINANCE_BLOCKER = 22;
export const MIN_LUMINANCE_WARNING = 45;
export const MAX_LUMINANCE_WARNING = 228;
export const MAX_LUMINANCE_BLOCKER = 246;
export const MIN_CONTRAST_WARNING = 18;
export const MIN_SHARPNESS_WARNING = 45;

export interface PhotoQualityMetrics {
    width: number;
    height: number;
    /** Mean perceptual luminance (0..255) */
    meanLuminance: number;
    /** Standard deviation of luminance (contrast indicator) */
    contrast: number;
    /** Variance of 4-neighbor Laplacian on grayscale pixels (sharpness indicator) */
    sharpness: number;
}

export interface PreparedAiPhoto {
    blob: Blob;
    width: number;
    height: number;
    metrics: PhotoQualityMetrics;
    /** Non-blocking quality advisories shown to the user before spending quota */
    warnings: string[];
    /** Severe defects that prevent a meaningful estimation */
    blockers: string[];
}

export interface QualityCanvasContext {
    imageSmoothingEnabled: boolean;
    imageSmoothingQuality: ImageSmoothingQuality;
    drawImage(image: unknown, dx: number, dy: number, dw: number, dh: number): void;
    getImageData(sx: number, sy: number, sw: number, sh: number): { data: Uint8ClampedArray };
}

export interface QualityCanvas {
    width: number;
    height: number;
    getContext(contextId: '2d'): QualityCanvasContext | null;
    toBlob(callback: BlobCallback, type?: string, quality?: number): void;
}

export interface AiPhotoPrepareDeps {
    decodeBitmap?: (file: Blob) => Promise<DecodedBitmap>;
    createCanvas?: () => QualityCanvas;
}

/**
 * Pure pixel-level quality heuristic (0 € server cost, runs in-browser before sending anything):
 * evaluates resolution, exposure/brightness, contrast and sharpness (Laplacian variance).
 */
export function evaluateImagePixels(
    rgba: Uint8ClampedArray,
    sampleWidth: number,
    sampleHeight: number,
    originalWidth: number,
    originalHeight: number
): { metrics: PhotoQualityMetrics; warnings: string[]; blockers: string[] } {
    const pixelCount = sampleWidth * sampleHeight;
    if (pixelCount === 0 || rgba.length < pixelCount * 4) {
        return {
            metrics: { width: originalWidth, height: originalHeight, meanLuminance: 0, contrast: 0, sharpness: 0 },
            warnings: [],
            blockers: ['No se han podido analizar los píxeles de la imagen'],
        };
    }

    const gray = new Float32Array(pixelCount);
    let sum = 0;
    for (let i = 0; i < pixelCount; i++) {
        const offset = i * 4;
        const lum = 0.299 * rgba[offset] + 0.587 * rgba[offset + 1] + 0.114 * rgba[offset + 2];
        gray[i] = lum;
        sum += lum;
    }

    const meanLuminance = sum / pixelCount;
    let varianceSum = 0;
    for (let i = 0; i < pixelCount; i++) {
        const diff = gray[i] - meanLuminance;
        varianceSum += diff * diff;
    }
    const contrast = Math.sqrt(varianceSum / pixelCount);

    // 4-neighbor discrete Laplacian variance on interior pixels
    let lapSum = 0;
    let lapSqSum = 0;
    let lapCount = 0;
    if (sampleWidth >= 3 && sampleHeight >= 3) {
        for (let y = 1; y < sampleHeight - 1; y++) {
            const row = y * sampleWidth;
            for (let x = 1; x < sampleWidth - 1; x++) {
                const idx = row + x;
                const lap =
                    gray[idx - sampleWidth] +
                    gray[idx + sampleWidth] +
                    gray[idx - 1] +
                    gray[idx + 1] -
                    4 * gray[idx];
                lapSum += lap;
                lapSqSum += lap * lap;
                lapCount++;
            }
        }
    }
    const lapMean = lapCount > 0 ? lapSum / lapCount : 0;
    const sharpness = lapCount > 0 ? Math.max(0, lapSqSum / lapCount - lapMean * lapMean) : 0;

    const warnings: string[] = [];
    const blockers: string[] = [];

    const shortEdge = Math.min(originalWidth, originalHeight);
    if (shortEdge < MIN_ACCEPTABLE_SHORT_EDGE) {
        blockers.push(`Resolución demasiado baja (${originalWidth}×${originalHeight} px)`);
    }

    if (meanLuminance < MIN_LUMINANCE_BLOCKER) {
        blockers.push('La foto está casi completamente oscura');
    } else if (meanLuminance < MIN_LUMINANCE_WARNING) {
        warnings.push('Iluminación algo oscura: puede aumentar el margen de error');
    } else if (meanLuminance > MAX_LUMINANCE_BLOCKER) {
        blockers.push('La foto está quemada por exceso de luz');
    } else if (meanLuminance > MAX_LUMINANCE_WARNING) {
        warnings.push('Exceso de brillo/sobreexposición: puede ocultar definición');
    }

    if (contrast < MIN_CONTRAST_WARNING) {
        warnings.push('Contraste muy bajo');
    }

    if (sharpness < MIN_SHARPNESS_WARNING) {
        warnings.push('Imagen algo borrosa o con poca nitidez');
    }

    return {
        metrics: {
            width: originalWidth,
            height: originalHeight,
            meanLuminance: Math.round(meanLuminance),
            contrast: Math.round(contrast),
            sharpness: Math.round(sharpness),
        },
        warnings,
        blockers,
    };
}

/**
 * Decodes a decrypted progress photo in memory, runs the local quality check, and renders
 * a compact <= 768 px JPEG/WebP blob ready for transient transmission to the AI estimator.
 */
export async function preparePhotoForAiEstimation(
    sourceBlob: Blob,
    deps: AiPhotoPrepareDeps = {}
): Promise<PreparedAiPhoto> {
    if (!sourceBlob || sourceBlob.size === 0) {
        throw new PhotoProcessingError('La foto está vacía');
    }

    const decodeBitmap = deps.decodeBitmap ?? defaultDecodeBitmap;
    const createCanvas = deps.createCanvas ?? defaultCreateCanvas;

    let bitmap: DecodedBitmap;
    try {
        bitmap = await decodeBitmap(sourceBlob);
    } catch {
        throw new PhotoProcessingError('No se pudo decodificar la foto descifrada');
    }

    try {
        // 1. Analyze quality on a small canvas (fast even on low-end phones)
        const sampleDims = computeResizedDimensions(bitmap.width, bitmap.height, ANALYSIS_MAX_EDGE);
        const analysisCanvas = createCanvas();
        analysisCanvas.width = sampleDims.width;
        analysisCanvas.height = sampleDims.height;
        const analysisCtx = analysisCanvas.getContext('2d');
        if (!analysisCtx) {
            throw new PhotoProcessingError('No se pudo inicializar el análisis local de imagen');
        }
        analysisCtx.imageSmoothingEnabled = true;
        analysisCtx.imageSmoothingQuality = 'medium';
        analysisCtx.drawImage(bitmap, 0, 0, sampleDims.width, sampleDims.height);
        const imageData = analysisCtx.getImageData(0, 0, sampleDims.width, sampleDims.height);

        const evaluation = evaluateImagePixels(
            imageData.data,
            sampleDims.width,
            sampleDims.height,
            bitmap.width,
            bitmap.height
        );

        // 2. Render resized <= 768 px image for the VLM
        const targetDims = computeResizedDimensions(bitmap.width, bitmap.height, AI_PHOTO_MAX_EDGE);
        const renderCanvas = createCanvas();
        renderCanvas.width = targetDims.width;
        renderCanvas.height = targetDims.height;
        const renderCtx = renderCanvas.getContext('2d');
        if (!renderCtx) {
            throw new PhotoProcessingError('No se pudo redimensionar la imagen para estimación');
        }
        renderCtx.imageSmoothingEnabled = true;
        renderCtx.imageSmoothingQuality = 'high';
        renderCtx.drawImage(bitmap, 0, 0, targetDims.width, targetDims.height);

        let blob: Blob | null = null;
        for (const quality of AI_QUALITY_STEPS) {
            const encoded = await encodeForAi(renderCanvas, quality);
            blob = encoded;
            if (encoded.size <= AI_PHOTO_MAX_BYTES) {
                break;
            }
        }
        if (!blob || blob.size > AI_PHOTO_MAX_BYTES) {
            throw new PhotoProcessingError('La foto redimensionada supera el tamaño máximo permitido');
        }

        return {
            blob,
            width: targetDims.width,
            height: targetDims.height,
            metrics: evaluation.metrics,
            warnings: evaluation.warnings,
            blockers: evaluation.blockers,
        };
    } finally {
        bitmap.close();
    }
}

async function encodeForAi(canvas: QualityCanvas, quality: number): Promise<Blob> {
    // Prefer JPEG for maximum cross-provider VLM compatibility and small size; fall back to WebP
    const jpeg = await toBlobAsync(canvas, 'image/jpeg', quality);
    if (jpeg && jpeg.size > 0 && jpeg.type === 'image/jpeg') {
        return jpeg;
    }
    const webp = await toBlobAsync(canvas, 'image/webp', quality);
    if (webp && webp.size > 0) {
        return webp;
    }
    throw new PhotoProcessingError('No se pudo codificar la foto para enviarla a la IA');
}

function toBlobAsync(canvas: QualityCanvas, type: string, quality: number): Promise<Blob | null> {
    return new Promise((resolve) => canvas.toBlob((b) => resolve(b), type, quality));
}

async function defaultDecodeBitmap(file: Blob): Promise<DecodedBitmap> {
    if (typeof createImageBitmap !== 'function') {
        throw new PhotoProcessingError('Este navegador no soporta createImageBitmap');
    }
    return createImageBitmap(file, { imageOrientation: 'from-image' });
}

function defaultCreateCanvas(): QualityCanvas {
    if (typeof document === 'undefined') {
        throw new PhotoProcessingError('Canvas no está disponible fuera del navegador');
    }
    return document.createElement('canvas') as unknown as QualityCanvas;
}

export type AiPhotoPreparerFn = (blob: Blob) => Promise<PreparedAiPhoto>;

export const AI_PHOTO_PREPARER = new InjectionToken<AiPhotoPreparerFn>('AI_PHOTO_PREPARER', {
    providedIn: 'root',
    factory: () => (blob: Blob) => preparePhotoForAiEstimation(blob),
});
