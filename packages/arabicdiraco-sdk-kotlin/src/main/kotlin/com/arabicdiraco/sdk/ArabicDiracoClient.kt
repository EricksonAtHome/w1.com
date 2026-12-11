package com.arabicdiraco.sdk

import kotlinx.serialization.Serializable
import okhttp3.OkHttpClient
import okhttp3.Request
import java.io.IOException

@Serializable
data class ArabicDiracoApiError(
    val code: String,
    val message: String,
    val requestId: String? = null
) : Exception(message)

@Serializable
data class Article(
    val id: String,
    val title: String,
    val slug: String,
    val summary: String? = null,
    val publishedAtUtc: String
)

class ArabicDiracoClient(
    private val baseUrl: String = "https://api.diraco.com",
    private var apiKey: String? = null,
    private var accessToken: String? = null
) {
    private val httpClient = OkHttpClient()

    fun setApiKey(key: String) {
        this.apiKey = key
    }

    fun setAccessToken(token: String) {
        this.accessToken = token
    }

    fun getStatus(): String {
        val requestBuilder = Request.Builder()
            .url("$baseUrl/api/v1/status")
            .get()

        apiKey?.let { requestBuilder.header("X-API-Key", it) }
        accessToken?.let { requestBuilder.header("Authorization", "Bearer $it") }

        val response = httpClient.newCall(requestBuilder.build()).execute()
        if (!response.isSuccessful) {
            throw IOException("Unexpected code $response")
        }
        return response.body?.string() ?: ""
    }
}
