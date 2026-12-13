from configparser import ConfigParser
from pathlib import Path
import unittest


PROFILE = (
    Path(__file__).resolve().parents[1]
    / "deploy"
    / "networkmanager"
    / "converter-machine-eth0.nmconnection"
)


class MachineEthernetProfileTests(unittest.TestCase):
    def setUp(self) -> None:
        parser = ConfigParser(interpolation=None)
        parser.optionxform = str
        with PROFILE.open(encoding="utf-8") as profile:
            parser.read_file(profile)
        self.profile = parser

    def test_profile_is_the_single_inactive_machine_interface(self):
        connection = self.profile["connection"]
        self.assertEqual("converter-machine-eth0", connection["id"])
        self.assertEqual("ethernet", connection["type"])
        self.assertEqual("eth0", connection["interface-name"])
        self.assertEqual("false", connection["autoconnect"])

    def test_profile_uses_the_planned_static_address_without_a_default_route(self):
        ipv4 = self.profile["ipv4"]
        self.assertEqual("manual", ipv4["method"])
        self.assertEqual("10.10.10.10/24", ipv4["address1"])
        self.assertEqual("true", ipv4["never-default"])
        self.assertEqual("true", ipv4["ignore-auto-dns"])
        self.assertEqual("2", ipv4["link-local"])
        self.assertNotIn("gateway", ipv4)
        self.assertNotIn("dns", ipv4)

    def test_profile_disables_ipv6(self):
        self.assertEqual("disabled", self.profile["ipv6"]["method"])


if __name__ == "__main__":
    unittest.main()
