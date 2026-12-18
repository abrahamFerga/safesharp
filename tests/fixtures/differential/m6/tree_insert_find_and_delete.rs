struct Node { key: i32, count: i32, left: Option<Box<Node>>, right: Option<Box<Node>> }
struct Tree { root: Option<Box<Node>>, nodes: i32 }

impl Tree {
    fn add(&mut self, key: i32) {
        let mut slot = &mut self.root;
        while let Some(node) = slot {
            if node.key == key { node.count += 1; return; }
            slot = if key < node.key { &mut node.left } else { &mut node.right };
        }
        *slot = Some(Box::new(Node { key, count: 1, left: None, right: None }));
        self.nodes += 1;
    }

    fn count_of(&self, key: i32) -> i32 {
        let mut node = &self.root;
        while let Some(n) = node {
            if n.key == key { return n.count; }
            node = if key < n.key { &n.left } else { &n.right };
        }
        0
    }

    fn remove(&mut self, key: i32) {
        let mut removed = 0;
        self.root = remove(self.root.take(), key, &mut removed);
        self.nodes -= removed;
    }
}

fn remove(node: Option<Box<Node>>, key: i32, removed: &mut i32) -> Option<Box<Node>> {
    let mut node = node?;
    if key < node.key { node.left = remove(node.left, key, removed); return Some(node); }
    if key > node.key { node.right = remove(node.right, key, removed); return Some(node); }
    *removed += 1;
    let left = node.left;
    let right = node.right;
    join(left, right)
}

fn join(left: Option<Box<Node>>, right: Option<Box<Node>>) -> Option<Box<Node>> {
    let Some(mut left) = left else { return right };
    left.right = join(left.right, right);
    Some(left)
}

fn main() {
    let mut tree = Tree { root: None, nodes: 0 };
    let mut key = 3;
    for _ in 0..14 { key = (key * 10 + 3) % 19; tree.add(key); }
    println!("{}", tree.count_of(key));
    for i in (0..19).step_by(2) { tree.remove(i); }
    println!("{}", tree.nodes);
}
