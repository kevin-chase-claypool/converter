idf_component_register(
    SRCS
        "app_main.c"
        "network.c"
        "http_service.c"
        "ota_service.c"
        "camera_service.c"
    INCLUDE_DIRS "."
    PRIV_REQUIRES
        app_update
        esp_app_format
        esp_driver_jpeg
        esp_driver_i2c
        esp_event
        esp_http_client
        esp_http_server
        esp_netif
        esp_eth
        esp_timer
        esp_video
        json
        mbedtls
        nvs_flash
)

target_add_binary_data(${COMPONENT_LIB} "ota_public_key.pem" BINARY)
