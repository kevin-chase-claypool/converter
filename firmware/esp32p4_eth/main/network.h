#pragma once

#include <stdbool.h>
#include <stdint.h>

#include "esp_err.h"

typedef struct {
    bool link_up;
    uint32_t speed_mbps;
    bool full_duplex;
    uint8_t mac[6];
} network_status_t;

esp_err_t network_start(void);
void network_get_status(network_status_t *status);
const char *network_ipv4_address(void);
const char *network_ipv4_netmask(void);
const char *network_ipv4_gateway(void);
