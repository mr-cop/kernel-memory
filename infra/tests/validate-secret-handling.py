#!/usr/bin/env python3

"""Verify that authorization keys stay out of ARM outputs and plain environment values."""

import json
from pathlib import Path


INFRA_ROOT = Path(__file__).resolve().parents[1]
KEY_PARAMETERS = {
    "KernelMemory__ServiceAuthorization__AccessKey1": "service-authorization-key-1",
    "KernelMemory__ServiceAuthorization__AccessKey2": "service-authorization-key-2",
}


def walk_deployments(template: dict):
    yield template
    for resource in template.get("resources", []):
        nested = resource.get("properties", {}).get("template")
        if nested is not None:
            yield from walk_deployments(nested)


def main() -> None:
    template = json.loads((INFRA_ROOT / "main.json").read_text(encoding="utf-8"))
    deployments = list(walk_deployments(template))

    for deployment in deployments:
        outputs = deployment.get("outputs", {})
        assert not ({"kmServiceAccessKey1", "kmServiceAccessKey2"} & outputs.keys()), \
            "Service authorization keys must not be deployment outputs"

    container_apps = [
        (deployment, resource)
        for deployment in deployments
        for resource in deployment.get("resources", [])
        if resource.get("type", "").lower() == "microsoft.app/containerapps"
    ]
    assert len(container_apps) == 1, "Expected exactly one Container App resource"

    container_deployment, container_app = container_apps[0]
    parameters = container_deployment["parameters"]
    for parameter_name in KEY_PARAMETERS:
        assert parameters[parameter_name]["type"] == "secureString", \
            f"{parameter_name} must remain a secure parameter"

    configuration = container_app["properties"]
    secrets = {item["name"]: item for item in configuration["configuration"]["secrets"]}
    environment = {
        item["name"]: item
        for item in configuration["template"]["containers"][0]["env"]
    }

    for parameter_name, secret_name in KEY_PARAMETERS.items():
        assert secrets[secret_name]["value"] == f"[parameters('{parameter_name}')]"
        assert environment[parameter_name] == {
            "name": parameter_name,
            "secretRef": secret_name,
        }, f"{parameter_name} must use a Container App secret reference"


if __name__ == "__main__":
    main()
