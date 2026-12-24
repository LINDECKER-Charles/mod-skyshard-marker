"""Small helpers to write shader node trees as expressions."""
import bpy


class Tree:
    """Wraps a node tree; every method returns an output socket, and accepts sockets or constants."""

    def __init__(self, tree):
        self.t = tree

    def node(self, kind, **props):
        n = self.t.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def link(self, value, socket):
        if value is None:
            return
        if isinstance(value, bpy.types.NodeSocket):
            self.t.links.new(value, socket)
        elif socket.type == "RGBA" and not isinstance(value, (int, float)):
            socket.default_value = (*value, 1.0) if len(value) == 3 else value
        else:
            socket.default_value = value

    def math(self, op, a, b=None, c=None, clamp=False):
        n = self.node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for v, s in zip((a, b, c), n.inputs):
            self.link(v, s)
        return n.outputs[0]

    def add(self, a, b):
        return self.math("ADD", a, b)

    def sub(self, a, b):
        return self.math("SUBTRACT", a, b)

    def mul(self, a, b):
        return self.math("MULTIPLY", a, b)

    def div(self, a, b):
        return self.math("DIVIDE", a, b)

    def pow(self, a, b):
        return self.math("POWER", a, b)

    def vec(self, op, a, b=None, scale=None):
        n = self.node("ShaderNodeVectorMath", operation=op)
        self.link(a, n.inputs[0])
        self.link(b, n.inputs[1])
        if scale is not None:
            self.link(scale, n.inputs["Scale"])
        return n.outputs["Value" if op in ("DOT_PRODUCT", "LENGTH", "DISTANCE") else "Vector"]

    def xyz(self, v):
        n = self.node("ShaderNodeSeparateXYZ")
        self.link(v, n.inputs[0])
        return n.outputs[0], n.outputs[1], n.outputs[2]

    def combine(self, x=0.0, y=0.0, z=0.0):
        n = self.node("ShaderNodeCombineXYZ")
        for v, s in zip((x, y, z), n.inputs):
            self.link(v, s)
        return n.outputs[0]

    def smooth(self, x, lo, hi):
        """Smoothstep of x between lo and hi (lo > hi inverts it)."""
        n = self.node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP", clamp=True)
        self.link(x, n.inputs["Value"])
        flip = lo > hi
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = (hi, lo) if flip else (lo, hi)
        n.inputs["To Min"].default_value, n.inputs["To Max"].default_value = (1, 0) if flip else (0, 1)
        return n.outputs["Result"]

    def mix(self, f, a, b, blend="MIX"):
        n = self.node("ShaderNodeMix", data_type="RGBA", blend_type=blend, clamp_factor=True)
        self.link(f, n.inputs["Factor"])
        self.link(a, [s for s in n.inputs if s.name == "A" and s.type == "RGBA"][0])
        self.link(b, [s for s in n.inputs if s.name == "B" and s.type == "RGBA"][0])
        return [s for s in n.outputs if s.type == "RGBA"][0]

    def image(self, img, uv, extension="REPEAT", interpolation="Linear"):
        n = self.node("ShaderNodeTexImage", image=img, extension=extension, interpolation=interpolation)
        self.link(uv, n.inputs[0])
        return n.outputs["Color"], n.outputs["Alpha"]

    def noise(self, v, scale, detail=4.0, rough=0.55, w=None):
        n = self.node("ShaderNodeTexNoise", noise_dimensions="4D" if w is not None else "3D")
        self.link(v, n.inputs["Vector"])
        self.link(scale, n.inputs["Scale"])
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        if w is not None:
            self.link(w, n.inputs["W"])
        return n.outputs[0]

    def lum(self, c):
        n = self.node("ShaderNodeRGBToBW")
        self.link(c, n.inputs[0])
        return n.outputs[0]

    def bump(self, height, strength, distance):
        n = self.node("ShaderNodeBump")
        self.link(strength, n.inputs["Strength"])
        self.link(distance, n.inputs["Distance"])
        self.link(height, n.inputs["Height"])
        return n.outputs[0]

    def principled(self, colour, rough=0.9, normal=None, **inputs):
        n = self.node("ShaderNodeBsdfPrincipled")
        self.link(colour, n.inputs["Base Color"])
        self.link(rough, n.inputs["Roughness"])
        self.link(normal, n.inputs["Normal"])
        for k, v in inputs.items():
            self.link(v, n.inputs[k.replace("_", " ")])
        return n.outputs[0]

    def emission(self, colour, strength=1.0):
        n = self.node("ShaderNodeEmission")
        self.link(colour, n.inputs[0])
        self.link(strength, n.inputs[1])
        return n.outputs[0]

    def mix_shader(self, f, a, b):
        n = self.node("ShaderNodeMixShader")
        self.link(f, n.inputs[0])
        self.t.links.new(a, n.inputs[1])
        self.t.links.new(b, n.inputs[2])
        return n.outputs[0]

    def add_shader(self, a, b):
        n = self.node("ShaderNodeAddShader")
        self.t.links.new(a, n.inputs[0])
        self.t.links.new(b, n.inputs[1])
        return n.outputs[0]

    def transparent(self):
        return self.node("ShaderNodeBsdfTransparent").outputs[0]

    def group(self, group, **inputs):
        n = self.node("ShaderNodeGroup")
        n.node_tree = group
        for k, v in inputs.items():
            self.link(v, n.inputs[k])
        return n.outputs[0]


def material(name):
    m = bpy.data.materials.new(name)
    m.node_tree.nodes.clear()
    t = Tree(m.node_tree)
    out = t.node("ShaderNodeOutputMaterial")
    return m, t, lambda shader: m.node_tree.links.new(shader, out.inputs["Surface"])


def clock(tree, fps):
    """Seconds since the first frame, as a value node driven by the frame number."""
    n = tree.node("ShaderNodeValue")
    d = n.outputs[0].driver_add("default_value").driver
    d.expression = f"frame/{fps}"
    return n.outputs[0]
