#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
impl Node {
    fn new(value: i32, next: Option<Box<Node>>) -> Node { Node { Value: value, Next: next } }
    fn Find(&self, value: i32) -> Option<&Node> {
        if self.Value == value { return Some(self); }
        match &self.Next { None => None, Some(next) => next.Find(value) }
    }
    fn Find_mut(&mut self, value: i32) -> Option<&mut Node> {
        if self.Value == value { return Some(self); }
        match &mut self.Next { None => None, Some(next) => next.Find_mut(value) }
    }
}
struct Chain { Head: Option<Box<Node>> }
impl Chain {
    fn new() -> Chain { Chain { Head: None } }
    fn First(&self) -> Option<&Node> { self.Head.as_deref() }
    fn First_mut(&mut self) -> Option<&mut Node> { self.Head.as_deref_mut() }
    fn At(&self, mut index: i32) -> Option<&Node> {
        let mut n = &self.Head;
        while n.is_some() && index > 0 { n = &n.as_ref().unwrap().Next; index -= 1; }
        n.as_deref()
    }
    fn At_mut(&mut self, mut index: i32) -> Option<&mut Node> {
        let mut n = &mut self.Head;
        while n.is_some() && index > 0 { n = &mut n.as_mut().unwrap().Next; index -= 1; }
        n.as_deref_mut()
    }
    fn Push(&mut self, value: i32) { self.Head = Some(Box::new(Node::new(value, self.Head.take()))); }
}
fn Run() -> i32 {
    let mut c = Chain::new();
    c.Push(3);
    c.Push(2);
    c.Push(1);
    c.First_mut().unwrap().Value = 10;
    c.At_mut(1).unwrap().Value += 5;
    let last = c.At_mut(2);
    if let Some(last) = last { last.Value = last.Value * 4; }
    print!("{} {} {}", c.First().unwrap().Value, c.At(1).unwrap().Value, c.At(2).unwrap().Value);
    return c.First().unwrap().Value + c.At(1).unwrap().Value + c.At(2).unwrap().Value;
}
fn main() { std::process::exit(Run()); }
