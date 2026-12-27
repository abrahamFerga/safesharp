#![allow(unused, non_snake_case)]
struct Node { Value: i32 }
#[derive(Default)]
struct Slot { Node: Option<Box<Node>>, Name: Option<String>, Count: i32 }
struct Pair { Left: Slot, Right: Slot }
fn node(value: i32) -> Option<Box<Node>> { Some(Box::new(Node { Value: value })) }
fn text(name: &str) -> Option<String> { Some(name.to_string()) }
impl Slot {
    fn Fill(&mut self, value: i32) { self.Node = node(value); self.Count += 1; }
    fn Clear(&mut self) { self.Node = None; self.Name = None; }
}
fn Make(value: i32, name: &str) -> Slot { Slot { Node: node(value), Name: text(name), Count: 1 } }
fn Show(slot: &Slot) -> String { format!("{}/{}/{}", slot.Node.as_ref().map_or(0, |n| n.Value), slot.Name.as_deref().unwrap_or("-"), slot.Count) }
fn ShowPair(pair: &Pair) -> String { Show(&pair.Left) + " " + &Show(&pair.Right) }
fn Exchange(a: &mut Slot, b: &mut Slot) { let c = std::mem::take(a); *a = std::mem::take(b); *b = c; }
fn Replace(slot: &mut Slot, by: Slot) { *slot = by; }
fn Take(slot: &mut Slot) -> Slot { let old = std::mem::take(slot); slot.Count = old.Count + 100; old }
fn Twice(slot: &mut Slot) { Change(slot); Change(slot); }
fn Change(slot: &mut Slot) { if let Some(node) = &mut slot.Node { node.Value *= 2; } slot.Name = slot.Name.as_ref().map(|n| n.clone() + "x"); }
fn TryMake(value: i32, slot: &mut Slot) -> bool { if value < 0 { *slot = Slot::default(); return false; } *slot = Make(value, "made"); true }
fn Split(pair: Pair, left: &mut Slot, right: &mut Slot) { *left = pair.Left; *right = pair.Right; }
fn main() {
    let mut a = Make(1, "a");
    let mut b = Make(2, "b");
    Exchange(&mut a, &mut b);
    print!("{} {}\r\n", Show(&a), Show(&b));
    Twice(&mut a);
    Replace(&mut b, Make(3, "c"));
    let mut taken = Take(&mut b);
    b.Fill(9);
    Replace(&mut taken, b);
    let mut pair = Pair { Left: a, Right: taken };
    Exchange(&mut pair.Left, &mut pair.Right);
    let right = &mut pair.Right;
    right.Clear();
    right.Fill(20);
    Change(right);
    print!("{}\r\n", ShowPair(&pair));
    let left = &pair.Left;
    print!("{}{}\r\n", Show(left), left.Count);
    let part = &mut pair.Left.Node;
    *part = node(77);
    part.as_mut().unwrap().Value += 1;
    let mut last = Slot::default();
    a = Slot::default();
    Split(pair, &mut a, &mut last);
    for i in -1..2 { let mut made = Slot::default(); print!("{} ", TryMake(i, &mut made)); print!("{}\r\n", Show(&made)); TryMake(i, &mut last); }
    print!("{}\r\n", Show(&last));
}
