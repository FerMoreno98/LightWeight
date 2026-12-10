import {
    computeResizedDimensions,
    DecodedBitmap,
    MAX_VIEW_PLAINTEXT_BYTES,
    PHOTO_THUMB_MAX_EDGE,
    PHOTO_VIEW_MAX_EDGE,
    PhotoProcessingError,
    processProgressPhoto,
    RenderCanvas,
} from './photo-processing';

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

function fakeCanvasFactory(
    toBlobBehavior: (type: string | undefined, quality: number | undefined, width: number, height: number) => Blob | null
) {
    const created: Array<{ width: number; height: number; drawn: boolean }> = [];

    const createCanvas = (): RenderCanvas => {
        const record = { width: 0, height: 0, drawn: false };
        created.push(record);

        return {
            get width() {
                return record.width;
            },
            set width(v: number) {
                record.width = v;
            },
            get height() {
                return record.height;
            },
            set height(v: number) {
                record.height = v;
            },
            getContext() {
                return {
                    imageSmoothingEnabled: false,
                    imageSmoothingQuality: 'low',
                    drawImage() {
                        record.drawn = true;
                    },
                };
            },
            toBlob(callback, type, quality) {
                callback(toBlobBehavior(type, quality, record.width, record.height));
            },
        };
    };

    return { createCanvas, created };
}

describe('photo-processing', () => {
    describe('computeResizedDimensions', () => {
        it('scales landscape photos down so width equals maxEdge while preserving aspect ratio', () => {
            expect(computeResizedDimensions(4000, 3000, PHOTO_VIEW_MAX_EDGE)).toEqual({ width: 1600, height: 1200 });
            expect(computeResizedDimensions(4000, 3000, PHOTO_THUMB_MAX_EDGE)).toEqual({ width: 400, height: 300 });
        });

        it('scales portrait photos down so height equals maxEdge while preserving aspect ratio', () => {
            expect(computeResizedDimensions(3024, 4032, PHOTO_VIEW_MAX_EDGE)).toEqual({ width: 1200, height: 1600 });
            expect(computeResizedDimensions(3024, 4032, PHOTO_THUMB_MAX_EDGE)).toEqual({ width: 300, height: 400 });
        });

        it('never upscales images smaller than maxEdge', () => {
            expect(computeResizedDimensions(800, 600, PHOTO_VIEW_MAX_EDGE)).toEqual({ width: 800, height: 600 });
            expect(computeResizedDimensions(250, 320, PHOTO_THUMB_MAX_EDGE)).toEqual({ width: 250, height: 320 });
        });

        it('throws PhotoProcessingError for invalid dimensions', () => {
            expect(() => computeResizedDimensions(0, 100, 1600)).toThrow(PhotoProcessingError);
            expect(() => computeResizedDimensions(100, -5, 1600)).toThrow(PhotoProcessingError);
        });
    });

    describe('processProgressPhoto', () => {
        it('renders view (1600px) and thumb (400px) as WebP and always closes the bitmap', async () => {
            const bitmap = fakeBitmap(3000, 4000);
            const { createCanvas, created } = fakeCanvasFactory((type) =>
                type === 'image/webp' ? new Blob([new Uint8Array(100)], { type: 'image/webp' }) : null
            );

            const result = await processProgressPhoto(new Blob([new Uint8Array(10)]), {
                decodeBitmap: async () => bitmap,
                createCanvas,
            });

            expect(result.viewDimensions).toEqual({ width: 1200, height: 1600 });
            expect(result.thumbDimensions).toEqual({ width: 300, height: 400 });
            expect(result.mimeType).toBe('image/webp');
            expect(result.view.type).toBe('image/webp');
            expect(result.thumb.type).toBe('image/webp');
            expect(created).toHaveLength(2);
            expect(created.every((c) => c.drawn)).toBe(true);
            expect(bitmap.closed).toBe(true);
        });

        it('falls back to JPEG when the browser cannot encode WebP', async () => {
            const bitmap = fakeBitmap(1600, 1200);
            const { createCanvas } = fakeCanvasFactory((type) => {
                // Simulate older Safari returning image/png instead of image/webp
                if (type === 'image/webp') {
                    return new Blob([new Uint8Array(50)], { type: 'image/png' });
                }
                return new Blob([new Uint8Array(80)], { type: 'image/jpeg' });
            });

            const result = await processProgressPhoto(new Blob([new Uint8Array(10)]), {
                decodeBitmap: async () => bitmap,
                createCanvas,
            });

            expect(result.mimeType).toBe('image/jpeg');
            expect(result.view.type).toBe('image/jpeg');
            expect(result.thumb.type).toBe('image/jpeg');
            expect(bitmap.closed).toBe(true);
        });

        it('steps down quality automatically when the initial render exceeds the size ceiling', async () => {
            const bitmap = fakeBitmap(2000, 2000);
            const triedQualities: number[] = [];
            const { createCanvas } = fakeCanvasFactory((type, quality, width) => {
                if (type !== 'image/webp') {
                    return null;
                }
                if (width === PHOTO_VIEW_MAX_EDGE && quality !== undefined) {
                    triedQualities.push(quality);
                    // First quality step returns oversized blob, second step fits comfortably
                    const size = quality > 0.8 ? MAX_VIEW_PLAINTEXT_BYTES + 100 : 120_000;
                    return new Blob([new Uint8Array(size)], { type: 'image/webp' });
                }
                return new Blob([new Uint8Array(15_000)], { type: 'image/webp' });
            });

            const result = await processProgressPhoto(new Blob([new Uint8Array(10)]), {
                decodeBitmap: async () => bitmap,
                createCanvas,
            });

            expect(triedQualities).toEqual([0.85, 0.72]);
            expect(result.view.size).toBe(120_000);
            expect(bitmap.closed).toBe(true);
        });

        it('closes the bitmap even when encoding fails and rejects empty or unreadable files', async () => {
            await expect(processProgressPhoto(new Blob([]))).rejects.toBeInstanceOf(PhotoProcessingError);

            await expect(
                processProgressPhoto(new Blob([new Uint8Array(4)]), {
                    decodeBitmap: async () => {
                        throw new Error('corrupt');
                    },
                })
            ).rejects.toBeInstanceOf(PhotoProcessingError);

            const bitmap = fakeBitmap(1000, 1000);
            const { createCanvas } = fakeCanvasFactory(() => null);

            await expect(
                processProgressPhoto(new Blob([new Uint8Array(4)]), {
                    decodeBitmap: async () => bitmap,
                    createCanvas,
                })
            ).rejects.toBeInstanceOf(PhotoProcessingError);
            expect(bitmap.closed).toBe(true);
        });
    });
});
