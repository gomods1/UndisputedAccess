import pefile, capstone, sys
pe = pefile.PE(r"S:\steam\steamapps\common\Undisputed\GameAssembly.dll", fast_load=True)
pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY['IMAGE_DIRECTORY_ENTRY_EXPORT']])
exp = {e.name.decode(): e.address for e in pe.DIRECTORY_ENTRY_EXPORT.symbols if e.name}
base = pe.OPTIONAL_HEADER.ImageBase
md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_64)
def dis(rva, n=40):
    data = pe.get_data(rva, 400)
    for i, ins in enumerate(md.disasm(data, base+rva)):
        print(hex(ins.address-base), ins.mnemonic, ins.op_str)
        if i >= n: break
for name in sys.argv[1:]:
    if name.startswith("0x"): rva = int(name,16)
    else: rva = exp[name]
    print("==", name, hex(rva)); dis(rva)
