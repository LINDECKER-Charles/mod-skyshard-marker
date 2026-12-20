"""A version only goes to Nexus Mods once, with the archive of its release, and the API key never leaves the API for
the storage."""

import contextlib
import dataclasses
import io
import tempfile
import unittest
import urllib.error
from email.message import Message
from pathlib import Path
from unittest import mock

from release.nexus.__main__ import main
from release.nexus.api import NexusApi, completion_document
from release.nexus.changelog import parse_changelog
from release.nexus.declaration import NexusDeclaration, read_declaration, read_declarations
from release.nexus.publisher import NexusPlan, publish
from release.nexus.transport import NexusApiError, Session, Storage

UPLOAD = "0b8f2c4e-1d2a-4c3b-9e8f-7a6b5c4d3e2f"
STORAGE = "https://storage.example.test/part"
SECRET = "nexus-key-123"
PAGE = "https://www.nexusmods.com/skyrimspecialedition/mods/1"
DECLARATION = NexusDeclaration("esl", PAGE, "11", "22", "Skyshards Quest Markers - Tweaks and ESLed",
                               "SkyshardsQuestMarkers-{version}-esl.zip", "For users of Skyshards - Tweaks and ESLed.")
CHANGES = parse_changelog("## [1.2.0] - 2026-12-20\n\n- holds\n- compass\n\n## [1.1.0] - 2026-12-10\n\n- MCM\n\n"
                          "## [1.0.0] - 2026-12-01\n\n- first\n")


def published(version, position, **fields):
    return {"version": version, "position": position, "size_in_bytes": 1, "security_scan_status": "cleared",
            "supports_mod_managers": False, **fields}


class FakeApi:
    def __init__(self, versions, changelogs=(), states=("created", "available"), part_size=4):
        self.listed, self.changelog_entries = list(versions), list(changelogs)
        self.states, self.part_size = list(states), part_size
        self.calls, self.parts, self.scan = [], [], "quarantined"

    def versions(self, file_id):
        self.calls.append(f"versions {file_id}")
        return list(self.listed)

    def changelogs(self, mod_id):
        self.calls.append(f"changelogs {mod_id}")
        return self.changelog_entries

    def start_upload(self, filename, size):
        self.calls.append(f"start {filename}")
        count = -(-size // self.part_size)
        self.size = size
        return {"id": UPLOAD, "state": "created", "part_size_bytes": self.part_size,
                "part_presigned_urls": [f"{STORAGE}/{n}" for n in range(count)],
                "complete_presigned_url": f"{STORAGE}/complete"}

    def put_part(self, url, data):
        self.parts.append(data)
        return f"etag-{len(self.parts)}"

    def complete_upload(self, url, etags):
        self.calls.append(f"complete {len(etags)}")

    def finalise(self, upload):
        self.calls.append(f"finalise {upload}")

    def upload_state(self, upload):
        return self.states.pop(0) if self.states else "created"

    def create_version(self, file_id, request):
        self.calls.append(f"create {file_id}")
        self.request = request
        self.listed.append(published(request["version"], "3", size_in_bytes=self.size,
                                     security_scan_status=self.scan))
        return {"file": {}, "version": {"id": "9", "position": "3"}}

    def add_changelog(self, mod_id, version, changelog):
        self.calls.append(f"changelog {mod_id} {version}")
        self.changelog = changelog


class PublishTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.archive = Path(temporary.name) / "SkyshardsQuestMarkers-1.2.0-esl.zip"
        self.archive.write_bytes(b"0123456789")
        self.reports, self.waits = [], []

    def publish(self, api):
        publish(api, NexusPlan(DECLARATION, "1.2.0", self.archive, CHANGES), self.reports.append, self.waits.append)

    def test_sends_the_archive_in_parts_then_adds_the_version_and_its_changelog(self):
        api = FakeApi([published("1.0.0", "1"), published("1.1.0", "2", supports_mod_managers=True)])
        self.publish(api)
        self.assertEqual(api.calls, [
            "versions 22", f"start {self.archive.name}", "complete 3", f"finalise {UPLOAD}", "create 22",
            "versions 22", "changelogs 11", "changelog 11 1.2.0"])
        self.assertEqual(api.parts, [b"0123", b"4567", b"89"])
        self.assertEqual(self.waits, [5])
        self.assertEqual(api.request, {
            "upload_id": UPLOAD, "name": "Skyshards Quest Markers - Tweaks and ESLed",
            "description": "For users of Skyshards - Tweaks and ESLed.", "version": "1.2.0",
            "file_category": "main",
            "archive_existing_file": True, "update_mod_version": True, "allow_mod_manager_download": True})
        self.assertEqual(api.changelog, "holds\ncompass")
        self.assertTrue(self.reports[-1].startswith("::warning::"))

    def test_refuses_to_send_a_version_below_the_one_the_file_carries(self):
        api = FakeApi([published("1.0.0", "1"), published("1.3.0", "2"), published("1.3.0-beta.1", "3")])
        with self.assertRaisesRegex(ValueError, "1.3.0.*pas de retour"):
            self.publish(api)
        self.assertEqual(api.calls, ["versions 22"])

    def test_refuses_a_pre_release_before_any_call(self):
        api = FakeApi([published("1.0.0", "1")])
        with self.assertRaisesRegex(ValueError, "pré-release"):
            publish(api, NexusPlan(DECLARATION, "1.2.0-beta.1", self.archive, CHANGES), self.reports.append)
        self.assertEqual(api.calls, [])

    def test_a_version_already_on_the_file_is_never_sent_again(self):
        api = FakeApi([published("1.1.0", "2"), published("1.2.0", "3")],
                      changelogs=[{"version": "1.2.0", "entries": ["holds"]}])
        self.publish(api)
        self.assertEqual(api.calls, ["versions 22", "changelogs 11"])
        self.assertIn("déjà", self.reports[0])

    def test_a_rerun_adds_the_missing_changelog_since_the_previous_version(self):
        api = FakeApi([published("1.0.0", "1"), published("1.2.0", "2")])
        self.publish(api)
        self.assertEqual(api.changelog, "holds\ncompass\nMCM")

    def test_refuses_a_created_version_that_does_not_carry_the_archive(self):
        api = FakeApi([])
        api.create_version = lambda file_id, request: api.listed.append(published(request["version"], "1"))
        with self.assertRaises(ValueError):
            self.publish(api)

    def test_gives_up_when_the_upload_never_becomes_available(self):
        api = FakeApi([], states=())
        with self.assertRaises(ValueError):
            self.publish(api)
        self.assertNotIn("create 22", api.calls)

    def test_refuses_a_session_whose_parts_do_not_cover_the_archive(self):
        api = FakeApi([])
        start = api.start_upload
        api.start_upload = lambda name, size: {**start(name, size), "part_presigned_urls": []}
        with self.assertRaises(ValueError):
            self.publish(api)


class FakeResponse:
    def __init__(self, body=b"{}", headers=None):
        self.body, self.headers = body, Message()
        for key, value in (headers or {}).items():
            self.headers[key] = value

    def __enter__(self):
        return self

    def __exit__(self, *_):
        return False

    def read(self):
        return self.body


class FakeOpener:
    def __init__(self, *responses):
        self.responses, self.requests = list(responses), []

    def open(self, request, timeout):
        self.requests.append(request)
        response = self.responses.pop(0)
        if isinstance(response, Exception):
            raise response
        return response


class TransportTests(unittest.TestCase):
    def test_the_api_key_goes_to_the_api_only(self):
        api_opener = FakeOpener(FakeResponse(b'{"data": {"versions": []}}'))
        storage_opener = FakeOpener(FakeResponse(headers={"ETag": '"abc"'}),
                                    FakeResponse(b"<CompleteMultipartUploadResult/>"))
        api = NexusApi(Session(SECRET, api_opener), Storage(storage_opener))
        self.assertEqual(api.versions("22"), [])
        self.assertEqual(api.put_part(f"{STORAGE}/1", b"data"), "abc")
        api.complete_upload(f"{STORAGE}/complete", ["abc"])
        request = api_opener.requests[0]
        self.assertEqual(request.full_url, "https://api.nexusmods.com/v3/mod-files/22/versions")
        self.assertEqual(request.get_header("Apikey"), SECRET)
        for sent in storage_opener.requests:
            self.assertNotIn(SECRET, str(sent.header_items()))
        self.assertNotIn(SECRET, repr(api._session))

    def test_refuses_a_storage_address_that_is_not_https_and_a_failed_assembly(self):
        storage = Storage(FakeOpener(FakeResponse(b"<Error><Code>InvalidPart</Code></Error>")))
        with self.assertRaises(ValueError):
            storage.put_part("http://storage.example.test/part", b"data")
        with self.assertRaises(ValueError):
            storage.complete(f"{STORAGE}/complete", completion_document(["a"]))

    def test_a_refusal_carries_its_problem_detail(self):
        body = io.BytesIO(b'{"title": "Unprocessable", "detail": "invalid",'
                          b' "errors": [{"pointer": "/version", "detail": "taken"}]}')
        refusal = urllib.error.HTTPError("https://api", 422, "Unprocessable", Message(), body)
        session = Session(SECRET, FakeOpener(refusal))
        with self.assertRaises(NexusApiError) as raised:
            session.call("GET", "/mod-files/1/versions")
        self.assertEqual(raised.exception.status, 422)
        self.assertIn("/version : taken", str(raised.exception))

    def test_the_completion_document_numbers_the_parts_in_order(self):
        self.assertEqual(completion_document(["a", "b&"]),
                         "<CompleteMultipartUpload><Part><PartNumber>1</PartNumber><ETag>a</ETag></Part>"
                         "<Part><PartNumber>2</PartNumber><ETag>b&amp;</ETag></Part></CompleteMultipartUpload>")


class CommandTests(unittest.TestCase):
    """The shipped declaration and .github/CHANGELOG.md, with the version 1.0.0 they always describe."""

    def run_main(self, command, version="1.0.0", environ=None, archive_name=None, file="esl"):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        expected = read_declaration(file).archive_name_of(version) if file in ("esl", "original") else "any.zip"
        archive = Path(temporary.name) / (archive_name or expected)
        archive.write_bytes(b"zip")
        connected = []
        argv = [command, "--version", version]
        if file is not None:
            argv += ["--file", file]
        if command == "publish":
            argv += ["--archive", str(archive)]
        output, errors = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(output), contextlib.redirect_stderr(errors):
            status = main(argv, environ or {}, connect=lambda key: connected.append(key) or Session(key))
        return status, output.getvalue(), errors.getvalue(), connected

    def declarations(self, **changes):
        """The shipped declarations, every file changed alike."""
        return mock.patch("release.nexus.__main__.read_declarations", return_value={
            key: dataclasses.replace(declaration, **changes) for key, declaration in read_declarations().items()})

    def published(self):
        """The shipped declarations, once the page exists and every file is uploaded."""
        return self.declarations(page=PAGE, mod_id="11", file_id="22")

    def test_check_describes_every_file_without_any_key_nor_network(self):
        status, output, _, connected = self.run_main("check", file=None)
        self.assertEqual(status, 0)
        for key in ("esl", "original"):
            self.assertIn(f"SkyshardsQuestMarkers-1.0.0-{key}.zip", output)
        self.assertIn("Skyshards Quest Markers - Tweaks and ESLed", output)
        self.assertIn("Skyshards Quest Markers - Original Skyshards", output)
        self.assertEqual(connected, [])

    def test_publish_names_its_file(self):
        with self.assertRaises(SystemExit), contextlib.redirect_stderr(io.StringIO()):
            self.run_main("publish", file=None)

    def test_publish_refuses_while_the_mod_page_does_not_exist(self):
        with self.declarations(page=None, mod_id=None, file_id=None):
            checked, output, _, _ = self.run_main("check")
            status, _, errors, connected = self.run_main("publish", environ={"NEXUS_API_KEY": SECRET})
        self.assertEqual(checked, 0)
        self.assertIn("la page à créer", output)
        self.assertEqual(status, 1)
        self.assertIn("modId", errors)
        self.assertEqual(connected, [])

    def test_publish_refuses_to_start_without_its_key(self):
        with self.published():
            status, _, errors, _ = self.run_main("publish")
        self.assertEqual(status, 1)
        self.assertIn("NEXUS_API_KEY", errors)

    def test_publish_refuses_the_archive_of_the_other_file_before_any_call(self):
        with self.published():
            status, _, errors, connected = self.run_main("publish", environ={"NEXUS_API_KEY": SECRET},
                                                         archive_name="SkyshardsQuestMarkers-1.0.0-original.zip")
        self.assertEqual(status, 1)
        self.assertIn("SkyshardsQuestMarkers-1.0.0-esl.zip", errors)
        self.assertNotIn(SECRET, errors)
        self.assertEqual(connected, [])

    def test_a_file_not_uploaded_yet_is_checked_but_never_published(self):
        with self.declarations(page=PAGE, mod_id="11", file_id=None):
            checked, output, _, _ = self.run_main("check")
            status, _, errors, connected = self.run_main("publish", file="original",
                                                         environ={"NEXUS_API_KEY": SECRET})
        self.assertEqual(checked, 0)
        self.assertIn("fichier à créer à la main", output)
        self.assertEqual(status, 1)
        self.assertIn("fileId", errors)
        self.assertEqual(connected, [])

    def test_refuses_an_unknown_file(self):
        status, _, errors, _ = self.run_main("check", archive_name="any.zip", file="ready")
        self.assertEqual(status, 1)
        self.assertIn("ready", errors)

    def test_refuses_a_version_that_changelog_does_not_describe(self):
        status, _, errors, _ = self.run_main("check", version="9.9.9", file=None)
        self.assertEqual(status, 1)
        self.assertIn("9.9.9", errors)


if __name__ == "__main__":
    unittest.main()
