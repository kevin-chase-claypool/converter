#include "network.h"

#include <string.h>

#include "esp_check.h"
#include "esp_eth.h"
#include "esp_event.h"
#include "esp_log.h"
#include "esp_mac.h"
#include "esp_netif.h"
#include "freertos/FreeRTOS.h"
#include "sdkconfig.h"

#define BOARD_ETH_MDC_GPIO 31
#define BOARD_ETH_MDIO_GPIO 52
#define BOARD_ETH_PHY_RESET_GPIO 51
#define BOARD_ETH_PHY_ADDRESS 1

static const char *TAG = "xytheta_net";

static portMUX_TYPE s_status_lock = portMUX_INITIALIZER_UNLOCKED;
static network_status_t s_status;
static esp_netif_t *s_netif;
static esp_eth_handle_t s_eth;

static void ethernet_event(void *arg, esp_event_base_t base, int32_t id, void *data)
{
    (void)arg;
    (void)base;

    if (id == ETHERNET_EVENT_CONNECTED && data != NULL) {
        const esp_eth_handle_t handle = *(esp_eth_handle_t *)data;
        eth_speed_t speed = ETH_SPEED_10M;
        eth_duplex_t duplex = ETH_DUPLEX_HALF;

        esp_eth_ioctl(handle, ETH_CMD_G_SPEED, &speed);
        esp_eth_ioctl(handle, ETH_CMD_G_DUPLEX_MODE, &duplex);

        portENTER_CRITICAL(&s_status_lock);
        s_status.link_up = true;
        s_status.speed_mbps = speed == ETH_SPEED_100M ? 100 : 10;
        s_status.full_duplex = duplex == ETH_DUPLEX_FULL;
        portEXIT_CRITICAL(&s_status_lock);
        ESP_LOGI(TAG, "Ethernet link up: %u Mbps, %s duplex", s_status.speed_mbps,
                 s_status.full_duplex ? "full" : "half");
    } else if (id == ETHERNET_EVENT_DISCONNECTED || id == ETHERNET_EVENT_STOP) {
        portENTER_CRITICAL(&s_status_lock);
        s_status.link_up = false;
        s_status.speed_mbps = 0;
        s_status.full_duplex = false;
        portEXIT_CRITICAL(&s_status_lock);
        ESP_LOGW(TAG, "Ethernet link down");
    }
}

static void ip_event(void *arg, esp_event_base_t base, int32_t id, void *data)
{
    (void)arg;
    (void)base;

    if (id == IP_EVENT_ETH_GOT_IP && data != NULL) {
        const ip_event_got_ip_t *event = data;
        ESP_LOGI(TAG, "Static IPv4 ready: " IPSTR ", gateway " IPSTR, IP2STR(&event->ip_info.ip),
                 IP2STR(&event->ip_info.gw));
    }
}

const char *network_ipv4_address(void)
{
    return CONFIG_XYTHETA_NET_IPV4_ADDRESS;
}

const char *network_ipv4_netmask(void)
{
    return CONFIG_XYTHETA_NET_IPV4_NETMASK;
}

const char *network_ipv4_gateway(void)
{
    return CONFIG_XYTHETA_NET_IPV4_GATEWAY;
}

void network_get_status(network_status_t *status)
{
    portENTER_CRITICAL(&s_status_lock);
    *status = s_status;
    portEXIT_CRITICAL(&s_status_lock);
}

esp_err_t network_start(void)
{
    esp_eth_mac_t *mac = NULL;
    esp_eth_phy_t *phy = NULL;
    esp_eth_netif_glue_handle_t glue = NULL;
    esp_err_t ret = ESP_OK;

    esp_netif_config_t netif_config = ESP_NETIF_DEFAULT_ETH();
    s_netif = esp_netif_new(&netif_config);
    ESP_GOTO_ON_FALSE(s_netif != NULL, ESP_ERR_NO_MEM, fail, TAG, "Create Ethernet netif");
    ESP_GOTO_ON_ERROR(esp_netif_set_hostname(s_netif, "xytheta-esp32p4"), fail, TAG, "Set hostname");

    ESP_GOTO_ON_ERROR(esp_netif_dhcpc_stop(s_netif), fail, TAG, "Stop DHCP client");
    esp_netif_ip_info_t ip = {0};
    ESP_GOTO_ON_ERROR(esp_netif_str_to_ip4(CONFIG_XYTHETA_NET_IPV4_ADDRESS, &ip.ip), fail, TAG,
                      "Parse IPv4 address");
    ESP_GOTO_ON_ERROR(esp_netif_str_to_ip4(CONFIG_XYTHETA_NET_IPV4_NETMASK, &ip.netmask), fail, TAG,
                      "Parse IPv4 netmask");
    ESP_GOTO_ON_ERROR(esp_netif_str_to_ip4(CONFIG_XYTHETA_NET_IPV4_GATEWAY, &ip.gw), fail, TAG,
                      "Parse IPv4 gateway");
    ESP_GOTO_ON_ERROR(esp_netif_set_ip_info(s_netif, &ip), fail, TAG, "Set static IPv4 configuration");

    eth_mac_config_t mac_config = ETH_MAC_DEFAULT_CONFIG();
    eth_phy_config_t phy_config = ETH_PHY_DEFAULT_CONFIG();
    phy_config.phy_addr = BOARD_ETH_PHY_ADDRESS;
    phy_config.reset_gpio_num = BOARD_ETH_PHY_RESET_GPIO;

    eth_esp32_emac_config_t emac_config = ETH_ESP32_EMAC_DEFAULT_CONFIG();
    emac_config.smi_gpio.mdc_num = BOARD_ETH_MDC_GPIO;
    emac_config.smi_gpio.mdio_num = BOARD_ETH_MDIO_GPIO;

    mac = esp_eth_mac_new_esp32(&emac_config, &mac_config);
    ESP_GOTO_ON_FALSE(mac != NULL, ESP_ERR_NO_MEM, fail, TAG, "Create ESP32 EMAC");
    phy = esp_eth_phy_new_ip101(&phy_config);
    ESP_GOTO_ON_FALSE(phy != NULL, ESP_ERR_NO_MEM, fail, TAG, "Create IP101 PHY");

    esp_eth_config_t eth_config = ETH_DEFAULT_CONFIG(mac, phy);
    ESP_GOTO_ON_ERROR(esp_eth_driver_install(&eth_config, &s_eth), fail, TAG, "Install Ethernet driver");

    glue = esp_eth_new_netif_glue(s_eth);
    ESP_GOTO_ON_FALSE(glue != NULL, ESP_ERR_NO_MEM, fail, TAG, "Create Ethernet netif glue");
    ESP_GOTO_ON_ERROR(esp_netif_attach(s_netif, glue), fail, TAG, "Attach Ethernet netif");
    glue = NULL;

    ESP_GOTO_ON_ERROR(esp_event_handler_register(ETH_EVENT, ESP_EVENT_ANY_ID, ethernet_event, NULL), fail,
                      TAG, "Register Ethernet event handler");
    ESP_GOTO_ON_ERROR(esp_event_handler_register(IP_EVENT, IP_EVENT_ETH_GOT_IP, ip_event, NULL), fail, TAG,
                      "Register IPv4 event handler");

    memset(&s_status, 0, sizeof(s_status));
    ESP_GOTO_ON_ERROR(esp_eth_ioctl(s_eth, ETH_CMD_G_MAC_ADDR, s_status.mac), fail, TAG,
                      "Read Ethernet MAC address");
    ESP_LOGI(TAG, "MAC " MACSTR ", static IPv4 %s/%s, gateway %s", MAC2STR(s_status.mac),
             CONFIG_XYTHETA_NET_IPV4_ADDRESS, CONFIG_XYTHETA_NET_IPV4_NETMASK, CONFIG_XYTHETA_NET_IPV4_GATEWAY);

    ESP_GOTO_ON_ERROR(esp_eth_start(s_eth), fail, TAG, "Start Ethernet");
    return ESP_OK;

fail:
    if (glue != NULL) {
        esp_eth_del_netif_glue(glue);
    }
    if (s_eth != NULL) {
        esp_eth_driver_uninstall(s_eth);
        s_eth = NULL;
    }
    if (mac != NULL) {
        mac->del(mac);
    }
    if (phy != NULL) {
        phy->del(phy);
    }
    if (s_netif != NULL) {
        esp_netif_destroy(s_netif);
        s_netif = NULL;
    }
    return ret;
}
