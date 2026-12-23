import {
    AI_PHOTO_MAX_EDGE,
    evaluateImagePixels,
    preparePhotoForAiEstimation,
    QualityCanvas,
} from './photo-quality';
import { DecodedBitmap, PhotoProcessingError } from './photo-processing';

function solidRgba(width: number, height: number, value: number): Uint8ClampedArray {
    const data = new Uint8ClampedArray(width * height * 4);
    for (let i = 0; i < width * height; i++) {
        data[i * 4] = value;
        data[i * 4 + 1] = value;
        data[i * 4 + 2] = value;
        data[i * 4 + 3] = 255;
    }
    return data;
}

function checkerboardRgba(width: number, height: number, low = 80, high = 190): Uint8ClampedArray {
    const data = new Uint8ClampedArray(width * height * 4);
    for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
            const v = (x + y) % 2 === 0 ? low : high;
            const offset = (y * width + x) * 4;
            data[offset] = v;
            data[offset + 1] = v;
            data[offset + 2] = v;
            data[offset + 3] = 255;
        }
    }
    return data;
}

function fakeBitmap(width: number, height: number): DecodedBitmap & { closed: boolean } {
    const bmp = {
        width,
        height,
        closed: false,
        close() {
            bmp.closed = true;
        },
    };
    return bmp;
}

function fakeQualityCanvasFactory(
    pixelProvider: (w: number, h: number) => Uint8ClampedArray,
    toBlobBehavior: (type: string | undefined, quality: number | undefined, w: number, h: number) => Blob | null
) {
    const created: Array<{ width: number; height: number }> = [];

    const createCanvas = (): QualityCanvas => {
        const state = { width: 0, height: 0 };
        created.push(state);
        return {
            get width() {
                return state.width;
            },
            set width(v: number) {
                state.width = v;
            },
            get height() {
                return state.height;
            },
            set height(v: number) {
                state.height = v;
            },
            getContext() {
                return {
                    imageSmoothingEnabled: false,
                    imageSmoothingQuality: 'low',
                    drawImage() {
                        // no-op in jsdom stub
                    },
                    getImageData(_sx, _sy, sw, sh) {
                        return { data: pixelProvider(sw, sh) };
                    },
                };
            },
            toBlob(callback, type, quality) {
                callback(toBlobBehavior(type, quality, state.width, state.height));
            },
        };
    };

    return { createCanvas, created };
}

describe('photo-quality', () => {
    describe('evaluateImagePixels', () => {
        it('passes well-lit sharp images with adequate resolution without blockers or warnings', () => {
            const rgba = checkerboardRgba(32, 32, 75, 195);
            const result = evaluateImagePixels(rgba, 32, 32, 1200, 1600);

            expect(result.blockers).toEqual([]);
            expect(result.warnings).toEqual([]);
            expect(result.metrics.meanLuminance).toBeGreaterThan(100);
            expect(result.metrics.sharpness).toBeGreaterThan(100);
        });

        it('flags nearly black images and tiny resolutions as blockers', () => {
            const rgba = solidRgba(16, 16, 10);
            const result = evaluateImagePixels(rgba, 16, 16, 180, 220);

            expect(result.blockers.length).toBeGreaterThanOrEqual(2);
        });

        it('flags flat low-contrast blurry images as warnings without blocking', () => {
            const rgba = solidRgba(32, 32, 120);
            const result = evaluateImagePixels(rgba, 32, 32, 1000, 1400);

            expect(result.blockers).toEqual([]);
            expect(result.warnings.length).toBeGreaterThanOrEqual(2);
        });

        it('flags overexposed images', () => {
            const rgba = solidRgba(16, 16, 250);
            const result = evaluateImagePixels(rgba, 16, 16, 1000, 1400);

            expect(result.blockers.some((b) => b.includes('quemada'))).toBe(true);
        });
    });

    describe('preparePhotoForAiEstimation', () => {
        it('resizes to 768px max edge, returns quality metrics and closes bitmap', async () => {
            const bitmap = fakeBitmap(1200, 1600);
            const { createCanvas, created } = fakeQualityCanvasFactory(
                (w, h) => checkerboardRgba(w, h, 80, 190),
                (type) => (type === 'image/jpeg' ? new Blob([new Uint8Array(80_000)], { type: 'image/jpeg' }) : null)
            );

            const prepared = await preparePhotoForAiEstimation(new Blob([new Uint8Array(10)]), {
                decodeBitmap: async () => bitmap,
                createCanvas,
            });

            expect(prepared.width).toBe(576);
            expect(prepared.height).toBe(AI_PHOTO_MAX_EDGE);
            expect(prepared.blob.type).toBe('image/jpeg');
            expect(prepared.blockers).toEqual([]);
            expect(prepared.warnings).toEqual([]);
            expect(created).toHaveLength(2);
            expect(bitmap.closed).toBe(true);
        });

        it('rejects empty blobs', async () => {
            await expect(preparePhotoForAiEstimation(new Blob([]))).rejects.toBeInstanceOf(PhotoProcessingError);
        });
    });
});
