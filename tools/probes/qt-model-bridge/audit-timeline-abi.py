"""Read-only RTTI/vtable inventory of the Viewer UI plugin, never a trace reader.

Research dependencies: pefile and capstone. Output stays under a caller's local
research directory. Addresses are discovery evidence, not supported APIs.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct

import pefile
from capstone import Cs, CS_ARCH_X86, CS_MODE_64


def audit(path):
    if path.name.lower() != "warpvizplugin.dll":
        raise ValueError("Only the Viewer WarpVizPlugin.dll is admitted")
    binary = path.read_bytes()
    if len(binary) > 128 * 1024 * 1024:
        raise ValueError("UI binary exceeds the research bound")
    pe = pefile.PE(data=binary)
    if pe.FILE_HEADER.Machine != 0x8664:
        raise ValueError("Expected the verified Windows x64 UI binary")
    base = pe.OPTIONAL_HEADER.ImageBase
    sections = {s.Name.rstrip(b"\0"): s for s in pe.sections}
    rdata, code = sections[b".rdata"], sections[b".text"]
    start, end = rdata.PointerToRawData, rdata.PointerToRawData + rdata.SizeOfRawData
    decoder = Cs(CS_ARCH_X86, CS_MODE_64)
    classes = []
    for name in ["WarpEventRow", "WarpMetricRow", "WarpFramesRow", "WarpMarkersRow",
                 "GridRow", "GridEventRow", "WarpScrubberModel", "WarpScrubberView",
                 "WarpMetricDelegate", "InteractiveWarpMetricDelegate", "GridAxisViewModel", "WarpSyncOverlay",
                 "WarpViz::WarpVizSession", "WarpViz::WarpDBProcessor", "WarpViz::WarpDBProcessorQt", "WarpViz::SamplingDataRange"]:
        namespace, short_name = name.split("::", 1) if "::" in name else ("UI", name)
        found = binary.find((".?AV" + short_name + "@" + namespace + "@NV@@").encode())
        if found < 0:
            continue
        descriptor = pe.get_rva_from_offset(found - 16)
        locators = []
        hit = binary.find(struct.pack("<I", descriptor), start, end)
        while hit >= 0:
            offset = hit - 12
            sig, displacement, _, _, _, own = struct.unpack_from("<6I", binary, offset)
            if sig == 1 and own == pe.get_rva_from_offset(offset):
                locators.append((own, displacement))
            hit = binary.find(struct.pack("<I", descriptor), hit + 1, end)
        entry = {"class": name, "typeRva": hex(descriptor), "vtables": []}
        for locator, displacement in locators:
            hit = binary.find(struct.pack("<Q", base + locator), start, end)
            while hit >= 0:
                table = {"rva": hex(pe.get_rva_from_offset(hit + 8)),
                         "objectOffset": displacement, "functions": []}
                for index in range(160):
                    rva = struct.unpack_from("<Q", binary, hit + 8 + 8 * index)[0] - base
                    if not code.VirtualAddress <= rva < code.VirtualAddress + code.Misc_VirtualSize:
                        break
                    instructions = []
                    for ins in decoder.disasm(pe.get_data(rva, 96), rva):
                        instructions.append(f"{ins.address:x}: {ins.mnemonic} {ins.op_str}")
                        if ins.mnemonic in ["ret", "int3", "jmp"] or len(instructions) >= 16:
                            break
                    table["functions"].append({"index": index, "rva": hex(rva),
                                               "instructions": instructions})
                entry["vtables"].append(table)
                hit = binary.find(struct.pack("<Q", base + locator), hit + 1, end)
        classes.append(entry)
    return {"schema": "NsightTimelineUiAbiAuditV1", "binary": path.name,
            "sha256": hashlib.sha256(binary).hexdigest(), "classes": classes}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    result = audit(args.dll)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_bytes(json.dumps(result, indent=2).encode("utf-8"))
    print(json.dumps({"sha256": result["sha256"], "classes": len(result["classes"]),
                      "output": str(args.output)}))
