import { describe, it, expect, vi } from 'vitest';
import { ArabicDiracoClient, ArabicDiracoApiError } from '@arabicdiraco/sdk';

describe('ArabicDiracoClient SDK', () => {
  it('instantiates with custom baseUrl and token', () => {
    const client = new ArabicDiracoClient({
      baseUrl: 'https://api.diraco.com',
      accessToken: 'test-token'
    });
    expect(client).toBeDefined();
  });

  it('injects Authorization header when accessToken is set', async () => {
    const mockFetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({ id: 'usr-1', email: 'user@diraco.com' })
    });

    const client = new ArabicDiracoClient({
      baseUrl: 'https://api.diraco.com',
      accessToken: 'bearer-abc',
      customFetch: mockFetch as any
    });

    const user = await client.getMe();
    expect(user.id).toBe('usr-1');
    expect(mockFetch).toHaveBeenCalledWith(
      'https://api.diraco.com/api/v1/users/me',
      expect.objectContaining({
        headers: expect.objectContaining({
          Authorization: 'Bearer bearer-abc'
        })
      })
    );
  });

  it('throws typed ArabicDiracoApiError on HTTP error status', async () => {
    const mockFetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 404,
      json: async () => ({
        code: 'ARTICLE_NOT_FOUND',
        message: 'Article was not found.',
        requestId: 'req-123'
      })
    });

    const client = new ArabicDiracoClient({
      baseUrl: 'https://api.diraco.com',
      customFetch: mockFetch as any
    });

    await expect(client.getArticleBySlugOrId('unknown-slug')).rejects.toThrow(ArabicDiracoApiError);

    try {
      await client.getArticleBySlugOrId('unknown-slug');
    } catch (err: any) {
      expect(err).toBeInstanceOf(ArabicDiracoApiError);
      expect(err.statusCode).toBe(404);
      expect(err.code).toBe('ARTICLE_NOT_FOUND');
      expect(err.requestId).toBe('req-123');
      expect(err.payload.message).toBe('Article was not found.');
    }
  });

  it('updates access token dynamically with setAccessToken', async () => {
    const mockFetch = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({ success: true })
    });

    const client = new ArabicDiracoClient({
      baseUrl: 'https://api.diraco.com',
      customFetch: mockFetch as any
    });

    client.setAccessToken('new-token-999');
    await client.getMe();

    expect(mockFetch).toHaveBeenCalledWith(
      'https://api.diraco.com/api/v1/users/me',
      expect.objectContaining({
        headers: expect.objectContaining({
          Authorization: 'Bearer new-token-999'
        })
      })
    );
  });
});
